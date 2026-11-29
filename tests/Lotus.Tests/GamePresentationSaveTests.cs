using System.Text.Json;
using Lotus.Core;
using Lotus.Core.Games;
using Lotus.Infrastructure.Games;
using Lotus.Infrastructure.Integrations;
using Xunit;

namespace Lotus.Tests;

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class GamePresentationSaveTests : IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"LotusPresentationSave-"+Guid.NewGuid());
    private string Profiles=>Path.Combine(root,"Profiles");
    private string Backups=>Path.Combine(root,"Backups");
    private static readonly GameEntry Game=new("Steam","1","Test Game");
    private static readonly GamePresentationPrefs Prefs=new(true,"display",1920,1080,60);
    private static readonly GamesViewModel.LowLatencyInfo Info=new("ok","game.exe",null,true);
    private sealed class Library : IGameLibrary {public LibraryScan Scan(IReadOnlyList<GameEntry> manual)=>new([],[]);}
    private sealed class Manual : IManualGameStore {public IReadOnlyList<GameEntry> Load()=>[];public void Save(IReadOnlyList<GameEntry> games) {}}
    private sealed class Launcher : IGameLauncher {public void Launch(GameEntry game)=>throw new InvalidOperationException("not a launch test");}
    private sealed class Processes : IGameProcessCheck {public bool Running;public bool IsRunning(GameEntry game)=>Running;}
    private sealed class Store : IGamePrefsStore
    {
        public bool Fail;public GamePrefsData Data=new();public GamePrefsData Load()=>Data;
        public void Save(GamePrefsData data) {if(Fail)throw new IOException("disk full");Data=data;}
    }
    private sealed class Display : IGameDisplayControl
    {
        public IReadOnlyList<GameDisplayMode> Modes()=>[new("display","Monitor",1920,1080,60,59.94)];
        public GameDisplayMode? Current(string device)=>new("display","Monitor",1920,1080,75,74.973);
        public bool SetHz(GameDisplayMode mode,int hz)=>throw new InvalidOperationException("Saving must not change the monitor");
    }
    private sealed class Pc : ISystemProfileSource {public SystemProfile Read()=>new("NVIDIA GeForce RTX 5060",8192,12,16_000,1920,1080,75,74.973,"AMD Ryzen 5 5500");}
    public GamePresentationSaveTests()=>Directory.CreateDirectory(Profiles);
    public void Dispose() {if(Directory.Exists(root))Directory.Delete(root,true);}
    private Task<int> Elevated(string[] args)
    {
        if(args[0]=="--rtss-apply") {RtssProfiles.Apply(JsonSerializer.Deserialize<RtssRequest>(File.ReadAllText(args[1]))!,Profiles,Backups);return Task.FromResult(0);}
        return Task.FromResult(RtssProfiles.Restore(args[1],Profiles,Backups)?0:4);
    }
    private GamesViewModel Vm(Store store,Processes? processes=null,Func<string[],Task<int>>? helper=null)=>new(new Library(),new Manual(),new Launcher(),new TextCatalog(),_=>{},processCheck:processes??new())
    {PlayPrefs=new(store,_=>{}),DisplayControl=new Display(),Rtss=new WindowsRtssIntegration(Profiles,Backups,helper??Elevated)};
    [Fact] public async Task SavePreparesAndVerifiesRtssWithoutTouchingHz()
    {
        var store=new Store();var vm=Vm(store);
        Assert.True(await vm.SavePresentationAsync(Game,Prefs,Info,false));
        var saved=store.Data.Games[Game.Key].Presentation;
        Assert.Equal("fluid",saved.AppliedLimiter);Assert.Equal(59.93,saved.Cap); // front edge by default, NVIDIA too (29/11/2026)
        Assert.Equal(59.94,saved.PreparedRate);
        Assert.Equal(0,saved.RequestedCap);Assert.Equal("game.exe",saved.Exe);
        Assert.Equal("fluid",vm.Rtss!.LimiterMode("game.exe"));
    }
    [Fact] public async Task ConsoleSixtySwitchesTo60HzWithRtssAndRestoresWhenOff()
    {
        var store=new Store();
        var vm=new GamesViewModel(new Library(),new Manual(),new Launcher(),new TextCatalog(),_=>{},profileSource:new Pc(),processCheck:new Processes())
            {PlayPrefs=new(store,_=>{}),DisplayControl=new Display(),Rtss=new WindowsRtssIntegration(Profiles,Backups,Elevated)};
        Assert.True(await vm.SetConsole60Async(Game,true,Info,false));
        var on=store.Data.Games[Game.Key];
        Assert.True(on.Prefer60);Assert.Equal("",vm.Console60Status);
        // Modo Console (21/11/2026): RivaTuner just under the real 60 Hz (a cap equal to it queued frames) and Fluidez pacing.
        Assert.Equal((true,60,59.93,"fluid"),(on.Presentation.Enabled,on.Presentation.Hz,on.Presentation.Cap,on.Presentation.AppliedLimiter));
        Assert.Equal(59.93,vm.Rtss!.LimiterCap("game.exe"));Assert.Equal("fluid",vm.Rtss.LimiterMode("game.exe"));
        Assert.False(on.Before60!.Enabled);
        Assert.True(await vm.SetConsole60Async(Game,false,Info,false));
        var off=store.Data.Games[Game.Key];
        Assert.False(off.Prefer60);Assert.False(off.Presentation.Enabled);Assert.Null(off.Before60);
        Assert.Empty(Directory.GetFiles(Profiles));
        // Without RivaTuner the graphics part still works and the status says why.
        Assert.True(await vm.SetConsole60Async(Game,true,Info with {State="noRtss"},false));
        Assert.True(store.Data.Games[Game.Key].Prefer60);Assert.NotEqual("",vm.Console60Status);
    }
    [Fact] public async Task PersonalizadoSavesAPresetThatUseThisModeApplies()
    {
        // José, 29/11/2026: Salvar keeps the preset; "Usar este modo" applies it and takes the "Em uso" badge.
        var store=new Store();
        var vm=new GamesViewModel(new Library(),new Manual(),new Launcher(),new TextCatalog(),_=>{},profileSource:new Pc(),processCheck:new Processes())
            {PlayPrefs=new(store,_=>{}),DisplayControl=new Display(),Rtss=new WindowsRtssIntegration(Profiles,Backups,Elevated)};
        Assert.True(await vm.UseConsoleModeAsync(Game,Info,false));
        Assert.True(await vm.SaveCustomAsync(Game,Prefs with {Limiter="responsive"},Info with {Api="Direct3D 12"},false));
        var kept=store.Data.Games[Game.Key];
        Assert.Equal(PlayModes.Console,PlayModes.Current(kept));                     // nothing applied yet
        Assert.Equal(("fluid","responsive"),(kept.Presentation.AppliedLimiter,kept.CustomPlan!.Limiter));
        Assert.Equal("fluid",vm.Rtss!.LimiterMode("game.exe"));
        Assert.True(await vm.UseCustomModeAsync(Game,Info with {Api="Direct3D 12"},false));
        var custom=store.Data.Games[Game.Key];
        Assert.Equal((PlayModes.Custom,"responsive",false),(PlayModes.Current(custom),custom.Presentation.AppliedLimiter,custom.Prefer60));
        Assert.Equal("responsive",vm.Rtss.LimiterMode("game.exe"));
        // With Personalizado in use, Salvar applies the new preset at once.
        Assert.True(await vm.SaveCustomAsync(Game,Prefs with {Limiter="fluid"},Info with {Api="Direct3D 12"},false));
        Assert.Equal("fluid",store.Data.Games[Game.Key].Presentation.AppliedLimiter);
        // Another card, then "Usar este modo" brings the kept preset back.
        Assert.True(await vm.UseConsoleModeAsync(Game,Info,false));
        Assert.Equal(PlayModes.Console,PlayModes.Current(store.Data.Games[Game.Key]));
        Assert.True(await vm.UseCustomModeAsync(Game,Info with {Api="Direct3D 12"},false));
        Assert.Equal(PlayModes.Custom,PlayModes.Current(store.Data.Games[Game.Key]));
        Assert.False(await vm.UseCustomModeAsync(new GameEntry("Steam","2","Other"),Info,false)); // nothing saved there
        // "Menor latência" chosen while Personalizado is in use comes back with its preset; the FrameGen choice is kept too.
        Assert.True(await vm.UsePresetAsync(Game,PacingPresets.LowLatency));
        Assert.True(await vm.UseConsoleModeAsync(Game,Info,false));
        Assert.Equal(PacingPresets.Straight,store.Data.Games[Game.Key].PacingPreset);
        Assert.True(await vm.UseCustomModeAsync(Game,Info with {Api="Direct3D 12"},false));
        var latency=store.Data.Games[Game.Key];
        Assert.Equal((PacingPresets.LowLatency,PacingPresets.GameLimiter,false),(latency.PacingPreset,latency.Presentation.AppliedLimiter,latency.CustomFrameGen));
    }
    [Fact] public void ConsoleModeKeepsTheFrameGenLimiterWhenThePlayerUsesFrameGen()
    {
        Assert.Equal("auto",GamesViewModel.ConsoleLimiter(Info)); // resolved later: Reflex on NVIDIA, front edge elsewhere
        Assert.Equal("auto",GamesViewModel.ConsoleLimiter(null));
        Assert.Equal("auto",GamesViewModel.ConsoleLimiter(Info with {FrameGen=true,UsesFrameGen=true}));
        Assert.Equal(60,GamesViewModel.ConsoleCap);
    }
    [Fact] public async Task RunningGamePreventsProfileOrPreferenceWrites()
    {
        var store=new Store();var vm=Vm(store,new(){Running=true});
        Assert.False(await vm.SavePresentationAsync(Game,Prefs,Info,false));
        Assert.Empty(store.Data.Games);Assert.Empty(Directory.GetFiles(Profiles));
    }
    [Fact] public async Task FailedPreferenceSaveRollsBackTheRtssFile()
    {
        var vm=Vm(new Store{Fail=true});
        Assert.False(await vm.SavePresentationAsync(Game,Prefs,Info,false));Assert.Empty(Directory.GetFiles(Profiles));
    }
    [Fact] public async Task DeclinedPermissionDoesNotEnableAPlan()
    {
        var store=new Store();var vm=Vm(store,helper:_=>Task.FromResult(1223));
        Assert.False(await vm.SavePresentationAsync(Game,Prefs,Info,false));Assert.Empty(store.Data.Games);
    }
    [Fact] public async Task DisableRestoresTheOriginalProfileAndPersistsOff()
    {
        var store=new Store();var vm=Vm(store);
        Assert.True(await vm.SavePresentationAsync(Game,Prefs,Info,false));
        Assert.True(await vm.SavePresentationAsync(Game,Prefs with {Enabled=false},Info,false));
        Assert.False(store.Data.Games[Game.Key].Presentation.Enabled);Assert.Empty(Directory.GetFiles(Profiles));
    }
    [Theory] [InlineData(false,"Vulkan")] [InlineData(true,"Vulkan")]
    public async Task UnsupportedReflexDoesNotWrite(bool nvidia,string api)
    {
        var store=new Store();var vm=Vm(store);
        Assert.False(await vm.SavePresentationAsync(Game,Prefs with {Limiter="responsive"},Info with {Nvidia=nvidia,Api=api},false));
        Assert.Empty(store.Data.Games);Assert.Empty(Directory.GetFiles(Profiles));
    }
    [Fact] public async Task AmdFrameGenerationDoesNotRequireNvidiaLimiter()
    {
        var store=new Store();var vm=Vm(store);
        Assert.True(await vm.SavePresentationAsync(Game,Prefs,Info with {Nvidia=false,UsesFrameGen=true},false));
        Assert.Equal("fluid",store.Data.Games[Game.Key].Presentation.AppliedLimiter);
    }
}
