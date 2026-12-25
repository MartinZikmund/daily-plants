using DailyPlants.Tests.TestDoubles;

namespace DailyPlants.Tests.Services;

/// <summary>
/// Updating on iOS, one section per way people can arrive at the version with the fix. Uno 7 looks for
/// settings in a new place, and 0.7.29 shipped without moving the old ones there.
/// </summary>
[TestClass]
public class IosUpdateTests
{
    private const double Precision = 0.01;

    private static readonly DateOnly April = new(2026, 4, 25);
    private static readonly DateOnly May = new(2026, 5, 25);
    private static readonly DateOnly December = new(2026, 12, 1);

    private readonly UpdatedPhone _phone = new();

    [TestCleanup]
    public void Cleanup() => _phone.Dispose();

    private static void ChooseImperial(AppPreferences preferences)
    {
        preferences.UseMetricUnits = false;
        preferences.WeightTrackingEnabled = true;
        preferences.HeightCm = 70;      // 0.5 stored inches here
        preferences.GoalWeight = 165;   // and pounds here
        preferences.ThemePreference = 2;
        preferences.Language = "cs";
        preferences.DisabledItemIds = "beans";
    }

    private static void ChooseMetric(AppPreferences preferences)
    {
        preferences.WeightTrackingEnabled = true;
        preferences.HeightCm = 178;
        preferences.GoalWeight = 75;
        preferences.TwentyOneTweaksEnabled = true;
    }

    private void ExpectImperialSettingsBack()
    {
        var preferences = _phone.Preferences;
        preferences.UseMetricUnits.Should().BeFalse();
        preferences.WeightTrackingEnabled.Should().BeTrue();
        preferences.HeightCm.Should().BeApproximately(177.8, Precision, "70 in is 177.8 cm");
        preferences.GoalWeight.Should().BeApproximately(74.84, Precision, "165 lb is 74.84 kg");
        preferences.ThemePreference.Should().Be(2);
        preferences.Language.Should().Be("cs");
        _phone.LanguageAtStart.Should().Be("cs", "dates and numbers follow this from the first start on");
        preferences.DisabledItemIds.Should().Be("beans");
        preferences.UnitsAreCanonical.Should().BeTrue();
        _phone.Settings.Old.Should().BeEmpty();
    }

    private static async Task<DateOnly[]> DatesToReviewAsync(IWeightReview review) =>
        [.. (await review.GetWeightsToReviewAsync()).Select(weight => weight.Date)];

    // ===== 1. From 0.5 or 0.6 straight to the fix =====

    [TestMethod]
    public async Task From05_WithPounds_BringsSettingsBackAndConvertsOnce()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180), (May, 176.4));

        var service = await _phone.StartFixedVersionAsync();

        ExpectImperialSettingsBack();
        (await _phone.ReadWeightsAsync()).Should().BeEquivalentTo([81.65, 80.01], o => o
            .WithStrictOrdering().Using<double>(c => c.Subject.Should().BeApproximately(c.Expectation, Precision)).WhenTypeIs<double>());
        (await DatesToReviewAsync(service)).Should().BeEmpty("the normal conversion took care of them");
    }

    [TestMethod]
    public async Task From05_WithKilograms_ChangesNoNumber()
    {
        await _phone.UseVersion05Async(ChooseMetric, (April, 81.5));

        var service = await _phone.StartFixedVersionAsync();

        _phone.Preferences.HeightCm.Should().Be(178);
        _phone.Preferences.GoalWeight.Should().Be(75);
        (await _phone.ReadWeightsAsync()).Should().Equal(81.5);
        (await DatesToReviewAsync(service)).Should().BeEmpty();
    }

    [TestMethod]
    public async Task From06_WithPounds_KeepsWhat06Converted()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180));
        await _phone.UseVersion06Async();
        var converted = await _phone.ReadWeightsAsync();

        var service = await _phone.StartFixedVersionAsync();

        ExpectImperialSettingsBack();
        (await _phone.ReadWeightsAsync()).Should().Equal(converted);
        (await DatesToReviewAsync(service)).Should().BeEmpty();
    }

    // ===== 2. 0.6, then 0.7.29 =====

    [TestMethod]
    public async Task From06Through0729_BringsSettingsBackAndLeavesWeightsAlone()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180));
        await _phone.UseVersion06Async();
        await _phone.UseVersion0729Async();
        var converted = await _phone.ReadWeightsAsync();

        var service = await _phone.StartFixedVersionAsync();

        ExpectImperialSettingsBack();
        (await _phone.ReadWeightsAsync()).Should().Equal(converted);
        (await DatesToReviewAsync(service)).Should().BeEmpty();
    }

    // ===== 3. 0.5 with kilograms, then 0.7.29 =====

    [TestMethod]
    public async Task From05WithKilogramsThrough0729_BringsSettingsBackAndLeavesWeightsAlone()
    {
        await _phone.UseVersion05Async(ChooseMetric, (April, 81.5));
        await _phone.UseVersion0729Async();

        var service = await _phone.StartFixedVersionAsync();

        _phone.Preferences.UseMetricUnits.Should().BeTrue();
        _phone.Preferences.WeightTrackingEnabled.Should().BeTrue();
        _phone.Preferences.TwentyOneTweaksEnabled.Should().BeTrue();
        _phone.Preferences.HeightCm.Should().Be(178);
        _phone.Preferences.GoalWeight.Should().Be(75);
        (await _phone.ReadWeightsAsync()).Should().Equal(81.5);
        (await DatesToReviewAsync(service)).Should().BeEmpty();
    }

    // ===== 4. 0.5 with pounds, then 0.7.29 =====

    [TestMethod]
    public async Task From05WithPoundsThrough0729_ConvertsSettingsAndAsksAboutWeights()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180), (May, 176.4));
        await _phone.UseVersion0729Async();

        var service = await _phone.StartFixedVersionAsync();

        ExpectImperialSettingsBack();
        (await DatesToReviewAsync(service)).Should().Equal(April, May);
        (await _phone.ReadWeightsAsync()).Should().Equal([180, 176.4], "nothing changes before the person says so");
    }

    [TestMethod]
    public async Task WeightReview_ConvertsOnlyTheChosenWeights()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180));
        await _phone.UseVersion0729Async(p => p.WeightTrackingEnabled = true, (December, 80));
        IWeightReview review = await _phone.StartFixedVersionAsync();

        await review.FinishWeightReviewAsync([April]);

        var weights = await _phone.ReadWeightsAsync();
        weights[0].Should().BeApproximately(81.65, Precision);
        weights[1].Should().Be(80);
    }

    [TestMethod]
    public async Task WeightReview_OnceAnswered_NeverAsksOrConvertsAgain()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180), (May, 176.4));
        await _phone.UseVersion0729Async();
        IWeightReview review = await _phone.StartFixedVersionAsync();
        await review.FinishWeightReviewAsync([April]);
        var answered = await _phone.ReadWeightsAsync();

        await review.FinishWeightReviewAsync([April, May]);
        IWeightReview nextStart = await _phone.StartFixedVersionAsync();
        await nextStart.FinishWeightReviewAsync([April, May]);

        (await DatesToReviewAsync(nextStart)).Should().BeEmpty();
        (await _phone.ReadWeightsAsync()).Should().Equal(answered);
    }

    [TestMethod]
    public async Task WeightReview_LeftForLater_AsksAgainButNotAboutNewWeights()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180), (May, 176.4));
        await _phone.UseVersion0729Async();
        var firstStart = await _phone.StartFixedVersionAsync();
        await firstStart.SaveWeightEntryAsync(new WeightEntry { Date = May, Weight = 80 });
        await firstStart.SaveWeightEntryAsync(new WeightEntry { Date = December, Weight = 79 });

        IWeightReview nextStart = await _phone.StartFixedVersionAsync();

        (await DatesToReviewAsync(nextStart)).Should().Equal([April], "the other two were typed after the fix");
        await nextStart.FinishWeightReviewAsync([April, May, December]);
        (await _phone.ReadWeightsAsync())[1..].Should().Equal(80, 79);
    }

    [TestMethod]
    public async Task WeightReview_WhenSavingFailsHalfway_ChangesNothingAndCanBeAnsweredAgain()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180), (May, 176.4));
        await _phone.UseVersion0729Async();
        IWeightReview review = await _phone.StartFixedVersionAsync();
        await _phone.ExecuteAsync(
            $"CREATE TRIGGER Full BEFORE UPDATE ON WeightEntries WHEN OLD.Date = '{IsoDate.ToStorage(May)}' BEGIN SELECT RAISE(FAIL, 'disk full'); END");

        var answering = () => review.FinishWeightReviewAsync([April, May]);

        await answering.Should().ThrowAsync<Exception>();
        (await _phone.ReadWeightsAsync()).Should().Equal(180, 176.4);

        await _phone.ExecuteAsync("DROP TRIGGER Full");
        IWeightReview nextStart = await _phone.StartFixedVersionAsync();
        await nextStart.FinishWeightReviewAsync(await DatesToReviewAsync(nextStart));
        (await _phone.ReadWeightsAsync())[0].Should().BeApproximately(81.65, Precision);
        (await _phone.ReadWeightsAsync())[1].Should().BeApproximately(80.01, Precision);
    }

    [TestMethod]
    public async Task WeightReview_KeepsTheOriginalNumbers()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180));
        await _phone.UseVersion0729Async();
        IWeightReview review = await _phone.StartFixedVersionAsync();
        await review.FinishWeightReviewAsync([April]);

        // Fails unless the backup row is there with the old number.
        await _phone.ExecuteAsync(
            "CREATE TABLE Checked (Ok INTEGER NOT NULL)");
        await _phone.ExecuteAsync(
            $"INSERT INTO Checked VALUES ((SELECT 1 FROM WeightUnitReview WHERE Date = '{IsoDate.ToStorage(April)}' AND Weight = 180))");
    }

    [TestMethod]
    public async Task From05WithPoundsThrough0729_WithoutWeights_AsksNothing()
    {
        await _phone.UseVersion05Async(ChooseImperial);
        await _phone.UseVersion0729Async();

        var service = await _phone.StartFixedVersionAsync();

        ExpectImperialSettingsBack();
        (await DatesToReviewAsync(service)).Should().BeEmpty();
    }

    // Two TestFlight builds in September converted the numbers without marking them as converted,
    // and 0.5 kept the number when only the unit was switched. Nobody is under 100 inches... or 100 cm.
    [TestMethod]
    public async Task From05WithPounds_WhenTheHeightCannotBeInches_ConvertsNoSetting()
    {
        await _phone.UseVersion05Async(p =>
        {
            p.UseMetricUnits = false;
            p.HeightCm = 177.8;
            p.GoalWeight = 75;
        }, (April, 81.6));
        await _phone.UseVersion0729Async();

        await _phone.StartFixedVersionAsync();

        _phone.Preferences.HeightCm.Should().Be(177.8);
        _phone.Preferences.GoalWeight.Should().Be(75);
        OldSettingsRecovery.Run(_phone.Settings).Weights.Should().Be(OldWeights.Unclear);
    }

    [TestMethod]
    [DataRow(false, (int)OldWeights.AllPounds)]
    [DataRow(true, (int)OldWeights.SomePounds)]
    public async Task OldWeights_DependOnWhether0729CouldAddAny(bool turnedOnWeightTracking, int expected)
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180));
        await _phone.UseVersion0729Async(p =>
        {
            if (turnedOnWeightTracking)
            {
                p.WeightTrackingEnabled = true;
            }
        });

        OldSettingsRecovery.Run(_phone.Settings).Weights.Should().Be((OldWeights)expected);
    }

    // Restoring a backup from 0.5 on 0.7.29 converts everything in it, so those weights are right.
    [TestMethod]
    public async Task BackupImportedOn0729_IsKeptAndNotTakenForPounds()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180));
        await _phone.ImportOnVersion0729Async("""
            {
              "version": "1.0",
              "dailyEntries": [],
              "weightEntries": [ { "date": "2026-04-25", "weight": 180 } ],
              "settings": { "dailyDozenEnabled": true, "weightTrackingEnabled": true, "useMetricUnits": false, "heightCm": 70, "goalWeight": 165, "themePreference": 1 }
            }
            """);
        var imported = await _phone.ReadWeightsAsync();
        imported[0].Should().BeApproximately(81.65, Precision);

        IWeightReview review = await _phone.StartFixedVersionAsync();

        _phone.Preferences.HeightCm.Should().BeApproximately(177.8, Precision);
        _phone.Preferences.ThemePreference.Should().Be(1);
        OldSettingsRecovery.Run(_phone.Settings).Weights.Should().Be(OldWeights.Unclear);
        PoundsGuess.Suggest(await review.GetWeightsToReviewAsync(), OldWeights.Unclear).Should().BeEmpty();
        (await _phone.ReadWeightsAsync()).Should().Equal(imported);
    }

    // ===== 5. Set up again on 0.7.29 =====

    [TestMethod]
    public async Task SettingsChosenOn0729_WinOverTheOldOnes()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180));
        await _phone.UseVersion0729Async(p =>
        {
            p.UseMetricUnits = true;
            p.WeightTrackingEnabled = true;
            p.HeightCm = 180;
            p.ThemePreference = 1;
        });

        await _phone.StartFixedVersionAsync();

        var preferences = _phone.Preferences;
        preferences.UseMetricUnits.Should().BeTrue();
        preferences.HeightCm.Should().Be(180);
        preferences.ThemePreference.Should().Be(1);
        preferences.GoalWeight.Should().BeApproximately(74.84, Precision, "only the goal was left as it was");
        preferences.Language.Should().Be("cs");
    }

    [TestMethod]
    public async Task LanguageChosenOn0729_WinsOverTheOldOne()
    {
        await _phone.UseVersion05Async(ChooseImperial);
        await _phone.UseVersion0729Async(p => p.Language = "de");

        await _phone.StartFixedVersionAsync();

        _phone.Preferences.Language.Should().Be("de");
        _phone.LanguageAtStart.Should().Be("de");
    }

    [TestMethod]
    public async Task OpeningSettingsOn0729_IsNotAChoice()
    {
        await _phone.UseVersion05Async(p =>
        {
            ChooseImperial(p);
            p.DailyDozenEnabled = false;
        }, (April, 180));
        await _phone.UseVersion0729Async();
        await _phone.OpenSettingsPageAsync();
        _phone.Settings.New.Should().ContainKey("UseMetricUnits", "opening the page writes it, which is the trap");

        await _phone.StartFixedVersionAsync();

        ExpectImperialSettingsBack();
        _phone.Preferences.DailyDozenEnabled.Should().BeFalse();
    }

    // ===== 6. New installs =====

    [TestMethod]
    public async Task NewInstall_LeavesNothingBehind()
    {
        var service = await _phone.StartFixedVersionAsync();

        _phone.Settings.New.Keys.Should().BeEquivalentTo("UnitsAreCanonical");
        (await DatesToReviewAsync(service)).Should().BeEmpty();
        var readingBackup = () => _phone.ExecuteAsync("DELETE FROM WeightUnitReview");
        await readingBackup.Should().ThrowAsync<SQLite.SQLiteException>("only people from 0.5 get that table");
    }

    // ===== Starting again, being killed, failing to save =====

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task SecondStart_ChangesNothing(bool through0729)
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180));
        if (through0729)
        {
            await _phone.UseVersion0729Async();
        }

        await _phone.StartFixedVersionAsync();
        var settings = _phone.Settings.New.ToDictionary();
        var weights = await _phone.ReadWeightsAsync();
        await _phone.StartFixedVersionAsync();

        _phone.Settings.New.Should().Equal(settings);
        (await _phone.ReadWeightsAsync()).Should().Equal(weights);
    }

    [TestMethod]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public async Task KilledAtAnyWrite_EndsUpTheSame(bool through0729, bool unsavedWritesSurvive)
    {
        var kills = 0;
        for (var writes = 0; ; writes++)
        {
            using UpdatedPhone phone = new();
            await phone.UseVersion05Async(p =>
            {
                ChooseImperial(p);
                p.DailyDozenEnabled = false;
            }, (April, 180), (May, 176.4));
            if (through0729)
            {
                await phone.UseVersion0729Async();
                await phone.OpenSettingsPageAsync();
            }

            phone.Settings.KillAfter(writes);
            OldSettingsRecovery.Run(phone.Settings);
            var killed = phone.Settings.WasKilled;
            phone.Settings.Restart(unsavedWritesSurvive);

            IWeightReview review = await phone.StartFixedVersionAsync();
            var toReview = await DatesToReviewAsync(review);
            toReview.Should().HaveCount(through0729 ? 2 : 0, $"it was killed after {writes} writes");
            await review.FinishWeightReviewAsync(toReview);

            phone.Preferences.HeightCm.Should().BeApproximately(177.8, Precision, $"it was killed after {writes} writes");
            phone.Preferences.GoalWeight.Should().BeApproximately(74.84, Precision);
            phone.Preferences.UseMetricUnits.Should().BeFalse();
            phone.Preferences.DailyDozenEnabled.Should().BeFalse();
            phone.LanguageAtStart.Should().Be("cs");
            phone.Settings.Old.Should().BeEmpty();
            (await phone.ReadWeightsAsync())[0].Should().BeApproximately(81.65, Precision);
            (await phone.ReadWeightsAsync())[1].Should().BeApproximately(80.01, Precision);

            if (!killed)
            {
                break;
            }

            kills++;
        }

        kills.Should().BeGreaterThan(10, "otherwise the loop stopped before it tested anything");
    }

    [TestMethod]
    public async Task KilledBetweenSettingsAndDatabase_StillAsksAboutTheWeights()
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180));
        await _phone.UseVersion0729Async();
        OldSettingsRecovery.Run(_phone.Settings);
        _phone.Settings.Old.Should().BeEmpty("so the old unit can't be looked up a second time");

        var service = await _phone.StartFixedVersionAsync();

        (await DatesToReviewAsync(service)).Should().Equal(April);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task WhenSettingsCannotBeSaved_StartsAnywayAndRecoversNextTime(bool through0729)
    {
        await _phone.UseVersion05Async(ChooseImperial, (April, 180));
        if (through0729)
        {
            await _phone.UseVersion0729Async();
        }

        _phone.Settings.CannotSave = true;
        var result = OldSettingsRecovery.Run(_phone.Settings);
        result.Failure.Should().BeOfType<IOException>();

        // The rest of that start runs on defaults, as if nothing had been written.
        _phone.Settings.Restart(keepUnsaved: false);
        _phone.Settings.CannotSave = true;
        await _phone.StartFixedVersionAsync();
        _phone.Settings.CannotSave = false;
        _phone.Settings.Restart(keepUnsaved: false);

        IWeightReview review = await _phone.StartFixedVersionAsync();
        ExpectImperialSettingsBack();
        var toReview = await DatesToReviewAsync(review);
        toReview.Should().HaveCount(through0729 ? 1 : 0);
        await review.FinishWeightReviewAsync(toReview);
        (await _phone.ReadWeightsAsync())[0].Should().BeApproximately(81.65, Precision, "converted exactly once");
    }
}
