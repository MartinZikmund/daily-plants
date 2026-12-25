using DailyPlants;
using DailyPlants.Services.Settings;
using UIKit;
using Uno.UI.Hosting;

// First, before anything can read a setting. Don't call ApplicationDataMigrator.MigrateSettings() on its
// own: it deletes the old values, and they are the only sign that the stored numbers are still pounds.
var oldSettings = OldSettingsRecovery.Run(new IosSettingsPlaces());

var host = UnoPlatformHostBuilder.Create()
    .App(() => new App { OldSettings = oldSettings })
    .UseAppleUIKit()
    .Build();

host.Run();
