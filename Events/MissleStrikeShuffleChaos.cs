using HarmonyLib;
using MidiPlayerTK;
using MTM101BaldAPI;
using MTM101BaldAPI.SaveSystem;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace ABWEvents.Events;

public class MissleStrikeShuffleChaos : MissleStrikeShuffleEvent
{
    public override void End()
    {
    }

    internal void Enrage() => guy.times++;

    private void Update()
    {
        if (raidusTime >= 5f)
            MissleStrikeShuffleGameManager.shuffleInstance.EndGame();
        if (raidusTime > 0f)
            raidusTime -= 0.1f * (Time.deltaTime * ec.PlayerTimeScale);
    }

    internal override void InRadius() => raidusTime += (Time.deltaTime * ec.PlayerTimeScale);
}

public class MissleStrikeShuffleGameManager : BaseGameManager
{
    [SerializeField] internal MissleStrikeShuffleChaos eventPre;
    [SerializeField] internal SceneObject pitstop;
    private MissleStrikeShuffleChaos shuffleEvent;
    public static MissleStrikeShuffleGameManager shuffleInstance { get; private set; }

    protected override void AwakeFunction() => shuffleInstance = this;

    private void OnDestroy()
    {
        // Reset force
        MusicManager.Instance.MidiPlayer.MPTK_EnablePresetDrum = false;
        MusicManager.Instance.MidiPlayer.MPTK_ChannelForcedPresetSet(9, -1, -1);
        //

        if (shuffleInstance == this)
            shuffleInstance = null;
    }

    public override void PrepareLevelGenerationData()
    {
        base.PrepareLevelGenerationData();
        levelObject.forcedNpcs = [];
        levelObject.minEvents = 0;
        levelObject.maxEvents = 0;
        levelObject.randomEvents = [];
        if (levelObject is CustomLevelGenerationParameters)
        {
            var ld = levelObject as CustomLevelGenerationParameters;
            ld.SetCustomModValue(ABWEventsPlugin.PLUGIN_GUID, "hyper_events", null);
            ld.SetCustomModValue(ABWEventsPlugin.PLUGIN_GUID, "hyper_event_chance", 0f);
            ld.SetCustomModValue(ABWEventsPlugin.PLUGIN_GUID, "bonus_events", null);
        }
    }

    private static readonly MethodInfo _EndSequence = AccessTools.Method(typeof(CoreGameManager), "EndSequence");
    public void EndGame()
    {
        var player = ec.Players[0];
        Time.timeScale = 0f;
        MusicManager.Instance.StopMidi();
        CoreGameManager.Instance.disablePause = true;
        CoreGameManager.Instance.GetCamera(0).UpdateTargets(player.transform, 0);
        CoreGameManager.Instance.GetCamera(0).offestPos = Vector3.up;
        CoreGameManager.Instance.GetCamera(0).SetControllable(false);
        CoreGameManager.Instance.GetCamera(0).matchTargetRotation = false;
        CoreGameManager.Instance.audMan.volumeModifier = 0.6f;
        StartCoroutine((IEnumerator)_EndSequence.Invoke(CoreGameManager.Instance, []));
        InputManager.Instance.Rumble(1f, 2f);
        HighlightManager.Instance.Highlight("steam_x", LocalizationManager.Instance.GetLocalizedText("Steam_Highlight_Lose"), string.Format(LocalizationManager.Instance.GetLocalizedText("Steam_Highlight_Lose_Desc"), LocalizationManager.Instance.GetLocalizedText(managerNameKey), LocalizationManager.Instance.GetLocalizedText(CoreGameManager.Instance.sceneObject.nameKey)), 2u, 0f, 0f, TimelineEventClipPriority.Standard);
    }

    public override void Initialize()
    {
        if (CoreGameManager.Instance.sceneObject.levelNo > CoreGameManager.Instance.lastLevelNumber)
        {
            CoreGameManager.Instance.SetLives(defaultLives, false);
            CoreGameManager.Instance.lastLevelNumber = CoreGameManager.Instance.sceneObject.levelNo;
        }
        base.Initialize();
        shuffleEvent = Instantiate(eventPre, ec.transform);
        shuffleEvent.Initialize(ec, new System.Random(CoreGameManager.Instance.Seed() + CoreGameManager.Instance.sceneObject.levelNo));
        var crng = new System.Random(CoreGameManager.Instance.Seed() + CoreGameManager.Instance.sceneObject.levelNo);
        foreach (var cell in ec.lights)
            if (crng.NextDouble() < (double)0.5f)
                cell.SetLight(false);
    }

    public override void BeginPlay()
    {
        base.BeginPlay();
        MusicManager.Instance.PlayMidi("TimeOut_MMP_Corrected", true);
        ModdedFileManager.Instance.saveData.saveAvailable = false;
        PlayerFileManager.Instance.savedGameData.saveAvailable = false;
        PlayerFileManager.Instance.Save();
    }

    // This method is from Level Studio although its for stealthy shit.
    protected override void VirtualUpdate()
    {
        base.VirtualUpdate();
        if (MusicManager.Instance.MidiPlaying && MusicManager.Instance.MidiPlayer.MPTK_MidiName == "TimeOut_MMP_Corrected")
        {
            MidiFilePlayer midiPlayer = MusicManager.Instance.MidiPlayer;
            midiPlayer.MPTK_ChannelEnableSet(7, spoopBegan ? !ec.Players[0].Invisible : false); // Pan flute disables
        }
    }

    public override void ExitedSpawn()
    {
        base.ExitedSpawn();
        BeginSpoopMode();
    }

    private bool spoopBegan;
    public override void BeginSpoopMode()
    {
        base.BeginSpoopMode();
        ec.StartEventTimers();
        shuffleEvent.Begin();
        spoopBegan = true;
    }

    public override void LoadNextLevel()
    {
        HighlightManager.Instance.Highlight("steam_completed", LocalizationManager.Instance.GetLocalizedText("Steam_Highlight_Win"), string.Format(LocalizationManager.Instance.GetLocalizedText("Steam_Highlight_Win_Desc"), CurrentLevel + 1), 2u, 0f, 0f, TimelineEventClipPriority.Standard);
        int distBonus = 0;
        if (ec.GetBaldi() != null)
        {
            distBonus = ec.NavigableDistance(ec.CellFromPosition(CoreGameManager.Instance.GetPlayer(0).transform.position), ec.CellFromPosition(ec.GetBaldi().transform.position), PathType.Nav);
            if (distBonus < 0)
            {
                distBonus = ec.NavigableDistance(ec.CellFromPosition(CoreGameManager.Instance.GetPlayer(0).transform.position), ec.CellFromPosition(ec.GetBaldi().transform.position), PathType.Const) * 2;
                if (distBonus < 0)
                    distBonus = 100;
            }
        }

        int stickerBonuses = CoreGameManager.Instance.GetStickerBonuses(ec.RemainingTime, distBonus, ec.map.PlayerDiscoveredCells);
        CoreGameManager.Instance.AddPoints(stickerBonuses, 0, playAnimation: false, includeInLevelTotal: false, multiply: true);
        CoreGameManager.Instance.saveMapAvailable = false;
        CoreGameManager.Instance.saveMapPurchased = false;
        for (int i = 0; i < 2 - CoreGameManager.Instance.Attempts; i++)
            CoreGameManager.Instance.AddPoints(CoreGameManager.Instance.GetPointsThisLevel(0), 0, playAnimation: false, includeInLevelTotal: false, multiply: false);

        PrepareToLoad();
        elevatorScreen = Object.Instantiate(elevatorScreenPre);
        elevatorScreen.OnLoadReady += base.LoadNextLevel;
        elevatorScreen.Initialize();
        if (time <= levelObject.timeBonusLimit)
            _ = levelObject.timeBonusVal;

        if (problems > 0)
            CoreGameManager.Instance.GradeVal += -Mathf.RoundToInt(gradeValue * ((float)correctProblems / (float)problems * 2f - 1f));

        elevatorScreen.ShowResults(time, Mathf.RoundToInt((float)stickerBonuses * Singleton<CoreGameManager>.Instance.YtpMultiplier));
        if (CoreGameManager.Instance.GetPoints(0) > 0)
            _ = levelObject.finalLevel;
    }

    protected override void LoadSceneObject(SceneObject sceneObject, bool restarting)
    {
        CoreGameManager.Instance.nextLevel = sceneObject;
        if (!levelObject.finalLevel || restarting)
            base.LoadSceneObject(pitstop, restarting);
        else
            base.LoadSceneObject(sceneObject, restarting);
    }

    public override void RestartLevel()
    {
        CoreGameManager.Instance.saveMapAvailable = true;
        PrepareToLoad();
        elevatorScreen = Instantiate(elevatorScreenPre);
        elevatorScreen.OnLoadReady += base.RestartLevel;
        elevatorScreen.Initialize();
        CoreGameManager.Instance.GetPoints(0);
    }

    protected override void AllNotebooks()
    {
        if (!allNotebooksFound)
        {
            MusicManager.Instance.MidiPlayer.MPTK_EnablePresetDrum = true;
            MusicManager.Instance.MidiPlayer.MPTK_ChannelForcedPresetSet(9, 16, 128); // Power Drums
        }
        base.AllNotebooks();
        foreach (Activity activity in ec.activities)
        {
            if (activity != lastActivity)
            {
                activity.Corrupt(false);
                activity.SetBonusMode(true);
            }
        }
        shuffleEvent.Enrage();
    }

    internal void Enrage() => shuffleEvent.Enrage();

    private int incorrect = 0;
    public override void ActivityCompleted(bool correct, Activity activity)
    {
        base.ActivityCompleted(correct, activity);
        if (!correct)
        {
            incorrect++;
            if (incorrect % 2 == 0) shuffleEvent.Enrage();
        }
    }
}

public class TimeOut_Shuffle : TimeOut
{
    [SerializeField] private float rate = 10f;
    private float timeToNextAnger = 5f;

    public override void Begin()
    {
        active = true; // Does not restart the music.
        ec.CloseSchool();
    }

    private void Update()
    {
        if (!active) return;
        timeToNextAnger -= Time.deltaTime * ec.NpcTimeScale;
        if (timeToNextAnger <= 0f)
        {
            timeToNextAnger = rate + timeToNextAnger;
            MissleStrikeShuffleGameManager.shuffleInstance.Enrage();
        }
    }
}