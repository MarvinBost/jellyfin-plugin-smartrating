using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Jellyfin.Plugin.SmartRating.Services;
using MediaBrowser.Common.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Jellyfin.Plugin.SmartRating.Tests;

public sealed class RatingStateStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "smartrating-tests-" + Guid.NewGuid().ToString("N"));
    private readonly string _plugins;
    private readonly string _configurations;

    public RatingStateStoreTests()
    {
        _plugins = Path.Combine(_root, "plugins");
        _configurations = Path.Combine(_plugins, "configurations");
        Directory.CreateDirectory(_plugins);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private RatingStateStore CreateStore()
    {
        var paths = new Mock<IApplicationPaths>();
        paths.SetupGet(p => p.PluginsPath).Returns(_plugins);
        paths.SetupGet(p => p.PluginConfigurationsPath).Returns(_configurations);
        return new RatingStateStore(paths.Object, NullLogger<RatingStateStore>.Instance);
    }

    [Fact]
    public void Etat_SurvitAUneNouvelleInstance()
    {
        var id = Guid.NewGuid();
        CreateStore().Set(id, "16");

        Assert.Equal("16", CreateStore().Get(id));
        Assert.True(File.Exists(Path.Combine(_configurations, "Jellyfin.Plugin.SmartRating.state.json")));
    }

    [Fact]
    public void MiseAJourDepuis100_ReprendLAncienEtat()
    {
        // Ce que la 1.0.0 laissait dans son dossier de données versionné.
        var id = Guid.NewGuid();
        var legacyDir = Path.Combine(_plugins, "Jellyfin.Plugin.SmartRating_1.0.0.0");
        Directory.CreateDirectory(legacyDir);
        File.WriteAllText(
            Path.Combine(legacyDir, "written-ratings.json"),
            JsonSerializer.Serialize(new Dictionary<Guid, string> { [id] = "12" }));

        var store = CreateStore();

        Assert.Equal("12", store.Get(id));
        Assert.True(File.Exists(Path.Combine(_configurations, "Jellyfin.Plugin.SmartRating.state.json")));
    }

    [Fact]
    public void ClassificationOfficielleDOrigine_EstConserveeEtSupprimable()
    {
        var id = Guid.NewGuid();
        CreateStore().SetBackup(id, new OfficialRatingBackup("FR-TP", WasLocked: false));

        var store = CreateStore();
        Assert.Equal(new OfficialRatingBackup("FR-TP", false), store.GetBackup(id));
        Assert.Contains(id, store.GetBackupIds());

        store.SetBackup(id, null);
        Assert.Null(CreateStore().GetBackup(id));
    }

    [Fact]
    public void SansEtat_RetourneNull()
    {
        Assert.Null(CreateStore().Get(Guid.NewGuid()));
    }
}
