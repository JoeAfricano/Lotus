using Lotus.Core;
using Lotus.Core.Localization;
using Lotus.Core.Maintenance;
using Lotus.Core.Updates;
using Xunit;

namespace Lotus.Tests;

// Fixes from the 22/12/2026 screen review: problems seen on the real app, each pinned by a test.
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class ReviewFixesTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "lotus-review-" + Guid.NewGuid().ToString("N"));
    public ReviewFixesTests() => Directory.CreateDirectory(dir);
    public void Dispose() { try { Directory.Delete(dir, true); } catch (IOException) { } }

    private sealed class NoRecycler : IFileRecycler { public bool Recycle(string path) => false; }
    private sealed class NoReveal : IFileRevealer { public void Reveal(string path) { } }

    // Arquivos e Armazenamento: reopening the tool cleared the place list and a bound ComboBox wrote -1 back,
    // so "Analisar" did nothing at all. The tool must pick a place again and scan.
    [Fact] public async Task StorageScansEvenAfterTheChoiceWasLost()
    {
        File.WriteAllBytes(Path.Combine(dir, "a.bin"), new byte[200]);
        var vm = new StorageViewModel(new StorageScanner(t => t == "USERPROFILE" ? dir : null, () => DateTime.UtcNow), new NoRecycler(), new NoReveal(),
            () => [], t => t == "USERPROFILE" ? dir : null, new TextCatalog(), new MemoryMaintenanceJournal(), ex => throw ex);
        vm.Load();
        vm.ScopeIndex = -1;           // what the ComboBox does when its items are cleared
        vm.Load();                    // the tool opened again
        Assert.Equal(0, vm.ScopeIndex);
        vm.ScopeIndex = -1;
        await vm.ScanAsync();
        Assert.True(vm.HasReport);
    }

    // Novidades showed "1.1.8 Beta" for the version named "Lotus 2.0.8 Beta": the title wins over the number rule.
    [Theory]
    [InlineData("Lotus 2.0.8 Beta", "2.1.8", "2.0.8 Beta")]
    [InlineData("", "2.1.0", "1.1 Beta")]
    [InlineData(null, "2.0.3", "1.0.3 Beta")]
    public void VersionNameComesFromTheTitle(string? title, string number, string expected) => Assert.Equal(expected, UpdateVersions.NameOf(title, number));

    // Tool tiles kept their last result in the old language after switching it.
    [Fact] public void LocalizedLineIsBuiltAgainInTheNewLanguage()
    {
        var text = new TextCatalog();
        var line = new LocalizedLine();
        var pt = line.Set(() => text["ClRecycleBin"]);
        text.SetLanguage("en-US");
        Assert.NotEqual(pt, line.Again());
        Assert.Equal("Recycle Bin", line.Again());
    }

    [Fact] public void PowerLossOnceIsSingularInBothLanguages()
    {
        var text = new TextCatalog();
        Assert.DoesNotContain("1 vezes", text.Format("CrPowerLossOne", 1));
        text.SetLanguage("en-US");
        Assert.Contains("once", text.Format("CrPowerLossOne", 1));
    }
}
