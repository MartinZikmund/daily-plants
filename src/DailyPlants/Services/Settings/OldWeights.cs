namespace DailyPlants.Services.Settings;

/// <summary>What the settings from version 0.5 say about the weights already in the database.</summary>
internal enum OldWeights
{
    /// <summary>Always kilograms, or converted by 0.6.</summary>
    Fine = 0,

    /// <summary>Typed in pounds, and 0.7 never offered a way to add any.</summary>
    AllPounds = 1,

    /// <summary>Typed in pounds, but the ones added in 0.7 may be kilograms.</summary>
    SomePounds = 2,

    /// <summary>The unit was pounds, but there are signs the numbers are metric already.</summary>
    Unclear = 3
}
