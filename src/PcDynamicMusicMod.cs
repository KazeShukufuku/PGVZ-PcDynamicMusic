/*
 * PcDynamicMusic
 *
 * Portions of the dynamic music state machine, MO3 order data, and channel
 * grouping logic are adapted from PvZ-Portable's src/Lawn/System/Music.cpp.
 *
 * PvZ-Portable:
 * Copyright (C) 2026 Zhou Qiankang <wszqkzqk@qq.com>
 * SPDX-License-Identifier: LGPL-3.0-or-later
 *
 * This file is licensed under LGPL-3.0-or-later.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Lawn;
using Microsoft.Xna.Framework.Media;
using MonoMod.RuntimeDetour;

namespace PcDynamicMusicMod;

internal static class ModLog
{
    private static readonly string LogPath = Path.Combine(AppContext.BaseDirectory, "mods", "PcDynamicMusic", "PcDynamicMusic.log");

    public static void Info(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(LogPath, DateTimeOffset.Now.ToString("O") + " " + message + Environment.NewLine);
        }
        catch
        {
        }
    }

    public static void Error(string message, Exception ex)
    {
        Info(message + ": " + ex);
    }
}

public static class StartupHook
{
    private static readonly List<IDisposable> Hooks = new();
    private static int _playMusicHookCalls;
    private static int _mediaPlayerHookCalls;
    private static int _xnaPlayMusicHookCalls;

    public static void Initialize()
    {
        try
        {
            ModLog.Info("StartupHook.Initialize begin");
            AddHook(InstanceMethod(typeof(Music), "MusicInit"), (MusicInitHookDelegate)MusicInitHook);
            AddHook(InstanceMethod(typeof(Music), "PlayMusic", typeof(MusicTune)), (PlayMusicHookDelegate)PlayMusicHook);
            AddHook(InstanceMethod(typeof(Music), "MakeSureMusicIsPlaying", typeof(MusicTune)), (MakeSureMusicIsPlayingHookDelegate)MakeSureMusicIsPlayingHook);
            AddHook(InstanceMethod(typeof(Music), "StopAllMusic"), (StopAllMusicHookDelegate)StopAllMusicHook);
            AddHook(InstanceMethod(typeof(Music), "FadeOut", typeof(int)), (FadeOutHookDelegate)FadeOutHook);
            AddHook(InstanceMethod(typeof(Music), "GameMusicPause", typeof(bool)), (GameMusicPauseHookDelegate)GameMusicPauseHook);
            AddHook(InstanceMethod(typeof(Board), "Update"), (BoardUpdateHookDelegate)BoardUpdateHook);
            AddHook(InstanceMethod(typeof(LawnApp), "SetMusicVolume", typeof(double)), (SetMusicVolumeHookDelegate)SetMusicVolumeHook);
            Type xnaMusicInterface = typeof(Sexy.MusicInterface).Assembly.GetType("Sexy.XNAMusicInterface") ??
                throw new TypeLoadException("Sexy.XNAMusicInterface");
            TryAddHook(InstanceMethod(xnaMusicInterface, "PlayMusic", typeof(int), typeof(int), typeof(float), typeof(float), typeof(bool)), (XNAMusicPlayMusicHookDelegate)XNAMusicPlayMusicHook);
            TryAddHook(InstanceMethod(xnaMusicInterface, "StopMusic", typeof(float)), (XNAMusicStopMusicHookDelegate)XNAMusicStopMusicHook);
            TryAddHook(InstanceMethod(xnaMusicInterface, "PauseMusic"), (XNAMusicPauseHookDelegate)XNAMusicPauseHook);
            TryAddHook(InstanceMethod(xnaMusicInterface, "ResumeMusic"), (XNAMusicResumeHookDelegate)XNAMusicResumeHook);
            TryAddHook(StaticMethod(typeof(MediaPlayer), "Play", typeof(Song)), (MediaPlayerPlayHookDelegate)MediaPlayerPlayHook);
            ModLog.Info("StartupHook.Initialize installed hooks: " + Hooks.Count);
        }
        catch (Exception ex)
        {
            ModLog.Error("Failed to install runtime hooks", ex);
            Console.WriteLine("[PcDynamicMusic] Failed to install runtime hooks: " + ex);
        }
    }

    private static void AddHook(MethodBase from, Delegate to)
    {
        Hook hook = new(from, to);
        hook.Apply();
        Hooks.Add(hook);
        ModLog.Info("Installed hook: " + from.DeclaringType?.FullName + "." + from.Name + " -> " + to.Method.Name);
    }

    private static void TryAddHook(MethodBase from, Delegate to)
    {
        try
        {
            AddHook(from, to);
        }
        catch (Exception ex)
        {
            ModLog.Error("Failed to install optional hook " + from.DeclaringType?.FullName + "." + from.Name, ex);
        }
    }

    private static MethodInfo InstanceMethod(Type type, string name, params Type[] parameterTypes)
    {
        return type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, parameterTypes, null) ??
            throw new MissingMethodException(type.FullName, name);
    }

    private static MethodInfo StaticMethod(Type type, string name, params Type[] parameterTypes)
    {
        return type.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, parameterTypes, null) ??
            throw new MissingMethodException(type.FullName, name);
    }

    private static MethodInfo HookMethod(string name)
    {
        return typeof(StartupHook).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic) ??
            throw new MissingMethodException(typeof(StartupHook).FullName, name);
    }

    private delegate void MusicInitOrig(Music music);
    private delegate void MusicInitHookDelegate(MusicInitOrig orig, Music music);
    private static void MusicInitHook(MusicInitOrig orig, Music music)
    {
        orig(music);
        Entry.MusicInit(music);
    }

    private delegate void PlayMusicOrig(Music music, MusicTune tune);
    private delegate void PlayMusicHookDelegate(PlayMusicOrig orig, Music music, MusicTune tune);
    private static void PlayMusicHook(PlayMusicOrig orig, Music music, MusicTune tune)
    {
        if (_playMusicHookCalls < 20)
        {
            _playMusicHookCalls++;
            ModLog.Info("PlayMusic hook called: " + tune);
        }

        if (!Entry.PlayMusic(music, tune))
            orig(music, tune);
    }

    private delegate void MakeSureMusicIsPlayingOrig(Music music, MusicTune tune);
    private delegate void MakeSureMusicIsPlayingHookDelegate(MakeSureMusicIsPlayingOrig orig, Music music, MusicTune tune);
    private static void MakeSureMusicIsPlayingHook(MakeSureMusicIsPlayingOrig orig, Music music, MusicTune tune)
    {
        ModLog.Info("MakeSureMusicIsPlaying hook called: " + tune);

        if (music.mCurMusicTune == tune)
            return;

        music.StopAllMusic();
        if (!Entry.PlayMusic(music, tune))
            orig(music, tune);
    }

    private delegate void StopAllMusicOrig(Music music);
    private delegate void StopAllMusicHookDelegate(StopAllMusicOrig orig, Music music);
    private static void StopAllMusicHook(StopAllMusicOrig orig, Music music)
    {
        Entry.StopAllMusic();
        orig(music);
    }

    private delegate void FadeOutOrig(Music music, int duration);
    private delegate void FadeOutHookDelegate(FadeOutOrig orig, Music music, int duration);
    private static void FadeOutHook(FadeOutOrig orig, Music music, int duration)
    {
        Entry.FadeOut(music, duration);
        orig(music, duration);
    }

    private delegate void GameMusicPauseOrig(Music music, bool pause);
    private delegate void GameMusicPauseHookDelegate(GameMusicPauseOrig orig, Music music, bool pause);
    private static void GameMusicPauseHook(GameMusicPauseOrig orig, Music music, bool pause)
    {
        if (!Entry.GameMusicPause(music, pause))
            orig(music, pause);
    }

    private delegate void BoardUpdateOrig(Board board);
    private delegate void BoardUpdateHookDelegate(BoardUpdateOrig orig, Board board);
    private static void BoardUpdateHook(BoardUpdateOrig orig, Board board)
    {
        orig(board);
        Entry.Update(board);
    }

    private delegate void SetMusicVolumeOrig(LawnApp app, double volume);
    private delegate void SetMusicVolumeHookDelegate(SetMusicVolumeOrig orig, LawnApp app, double volume);
    private static void SetMusicVolumeHook(SetMusicVolumeOrig orig, LawnApp app, double volume)
    {
        orig(app, volume);
        Entry.SetMusicVolume(volume);
    }

    private delegate void XNAMusicPlayMusicOrig(Sexy.MusicInterface musicInterface, int musicId, int offset, float fadeOut, float fadeIn, bool loop);
    private delegate void XNAMusicPlayMusicHookDelegate(XNAMusicPlayMusicOrig orig, Sexy.MusicInterface musicInterface, int musicId, int offset, float fadeOut, float fadeIn, bool loop);
    private static void XNAMusicPlayMusicHook(XNAMusicPlayMusicOrig orig, Sexy.MusicInterface musicInterface, int musicId, int offset, float fadeOut, float fadeIn, bool loop)
    {
        if (_xnaPlayMusicHookCalls < 40)
        {
            _xnaPlayMusicHookCalls++;
            ModLog.Info("XNAMusicInterface.PlayMusic hook called: musicId=" + musicId + ", offset=" + offset + ", fadeOut=" + fadeOut + ", fadeIn=" + fadeIn + ", loop=" + loop);
        }

        if (!Entry.PlayMusicById(musicId))
            orig(musicInterface, musicId, offset, fadeOut, fadeIn, loop);
    }

    private delegate void XNAMusicStopMusicOrig(Sexy.MusicInterface musicInterface, float fadeOut);
    private delegate void XNAMusicStopMusicHookDelegate(XNAMusicStopMusicOrig orig, Sexy.MusicInterface musicInterface, float fadeOut);
    private static void XNAMusicStopMusicHook(XNAMusicStopMusicOrig orig, Sexy.MusicInterface musicInterface, float fadeOut)
    {
        Entry.StopAllMusic();
        orig(musicInterface, fadeOut);
    }

    private delegate void XNAMusicPauseOrig(Sexy.MusicInterface musicInterface);
    private delegate void XNAMusicPauseHookDelegate(XNAMusicPauseOrig orig, Sexy.MusicInterface musicInterface);
    private static void XNAMusicPauseHook(XNAMusicPauseOrig orig, Sexy.MusicInterface musicInterface)
    {
        if (!Entry.PauseCurrentMusic())
            orig(musicInterface);
    }

    private delegate void XNAMusicResumeOrig(Sexy.MusicInterface musicInterface);
    private delegate void XNAMusicResumeHookDelegate(XNAMusicResumeOrig orig, Sexy.MusicInterface musicInterface);
    private static void XNAMusicResumeHook(XNAMusicResumeOrig orig, Sexy.MusicInterface musicInterface)
    {
        if (!Entry.ResumeCurrentMusic())
            orig(musicInterface);
    }

    private delegate void MediaPlayerPlayOrig(Song song);
    private delegate void MediaPlayerPlayHookDelegate(MediaPlayerPlayOrig orig, Song song);
    private static void MediaPlayerPlayHook(MediaPlayerPlayOrig orig, Song song)
    {
        if (_mediaPlayerHookCalls < 40)
        {
            _mediaPlayerHookCalls++;
            ModLog.Info("MediaPlayer.Play hook called: currentTune=" + Entry.CurrentTuneForLog);
        }

        if (!Entry.PlayCurrentMusicTune())
            orig(song);
    }
}

public static class Entry
{
    private static readonly DynamicMusicPlayer Player = new();
    private static bool _reportedMissing;
    private static Music? _currentMusic;

    public static void MusicInit(Music music)
    {
        _currentMusic = music;
        Player.TryInitialize();
    }

    public static bool PlayMusic(Music music, MusicTune tune)
    {
        _currentMusic = music;
        if (!Player.IsSupportedTune(tune))
        {
            ModLog.Info("Unsupported tune, falling back to original: " + tune);
            Player.Stop();
            return false;
        }

        if (!Player.TryInitialize())
        {
            ModLog.Info("TryInitialize returned false for tune: " + tune);
            ReportMissingOnce();
            return false;
        }

        if (!Player.Play(tune, DynamicMusicPlayer.GetLevelKey(music)))
        {
            ModLog.Info("Player.Play returned false for tune: " + tune);
            return false;
        }

        music.mCurMusicTune = tune;
        ModLog.Info("Dynamic music accepted tune: " + tune);
        return true;
    }

    public static bool PlayMusicById(int musicId)
    {
        Music? music = _currentMusic;
        if (music == null)
        {
            ModLog.Info("Cannot map musicId without current Music instance: " + musicId);
            return false;
        }

        MusicTune tune = (MusicTune)musicId;
        ModLog.Info("Mapped XNA musicId to tune: " + musicId + " -> " + tune);
        return PlayMusic(music, tune);
    }

    public static string CurrentTuneForLog => _currentMusic?.mCurMusicTune.ToString() ?? "<none>";

    public static bool PlayCurrentMusicTune()
    {
        Music? music = _currentMusic;
        if (music == null)
        {
            ModLog.Info("Cannot play current tune without current Music instance.");
            return false;
        }

        MusicTune tune = music.mCurMusicTune;
        ModLog.Info("MediaPlayer fallback mapped current tune: " + tune);
        return PlayMusic(music, tune);
    }

    public static void StopAllMusic()
    {
        Player.Stop();
    }

    public static void FadeOut(Music music, int duration)
    {
        Player.SetLevelContext(DynamicMusicPlayer.GetLevelKey(music));
        Player.Stop();
    }

    public static bool GameMusicPause(Music music, bool pause)
    {
        if (!Player.Active)
            return false;

        Player.SetPaused(pause);
        return true;
    }

    public static bool PauseCurrentMusic()
    {
        if (!Player.Active)
            return false;

        Player.SetPaused(true);
        return true;
    }

    public static bool ResumeCurrentMusic()
    {
        if (!Player.Active)
            return false;

        Player.SetPaused(false);
        return true;
    }

    public static void Update(Board board)
    {
        if (board == null || board.mPaused)
            return;

        Player.SetLevelContext(DynamicMusicPlayer.GetLevelKey(board));
        Player.Update(board.CountZombiesOnScreen());
    }

    public static void SetMusicVolume(double volume)
    {
        Player.SetGlobalVolume((float)volume);
    }

    private static void ReportMissingOnce()
    {
        if (_reportedMissing)
            return;

        _reportedMissing = true;
        ModLog.Info("Dynamic music disabled. Missing mainmusic.mo3 or bass.dll.");
        Console.WriteLine("[PcDynamicMusic] Dynamic music disabled. Put assets/mainmusic.mo3 and native/bass.dll under mods/PcDynamicMusic.");
    }
}

internal sealed class DynamicMusicPlayer
{
    private const int BurstEnterZombieCount = 10;
    private const int BurstExitZombieCount = 4;
    private const int BurstFadeInTicks = 400;
    private const int BurstHoldTicks = 800;
    private const int BurstFadeOutTicks = 800;
    private const int DrumsFadeOutTicks = 50;
    private const int NightFadeOutTicks = 1100;
    private const int NightMainFadeTicks = 400;
    private const int TrackCount = 30;

    private int _mainHandle;
    private int _nightDrumsHandle;
    private MusicTune _currentTune = MusicTune.None;
    private BurstState _burstState = BurstState.Off;
    private DrumsState _drumsState = DrumsState.Off;
    private int _burstCounter;
    private int _drumsCounter;
    private uint _queuedDrumOrder = uint.MaxValue;
    private float _globalVolume = 0.85f;
    private bool _initialized;
    private bool _resolverSet;
    private bool _active;
    private bool _paused;
    private string? _musicPath;
    private string? _currentLevelKey;
    private readonly Dictionary<string, ResumePosition> _resumePositions = new();
    private int _mainAnchorOrder;
    private int _nightDrumsAnchorOrder;

    public bool Active => _active;

    public bool IsSupportedTune(MusicTune tune)
    {
        return GetTuneProfile(tune) != null;
    }

    public bool TryInitialize()
    {
        if (_initialized)
            return true;

        string modRoot = Path.Combine(AppContext.BaseDirectory, "mods", "PcDynamicMusic");
        string bassPath = Path.Combine(modRoot, "native", NativeLibraryName);
        _musicPath = Path.Combine(modRoot, "assets", "mainmusic.mo3");

        if (!File.Exists(bassPath) || !File.Exists(_musicPath))
        {
            ModLog.Info("Missing resource. bassPath=" + bassPath + " exists=" + File.Exists(bassPath) + ", musicPath=" + _musicPath + " exists=" + File.Exists(_musicPath));
            return false;
        }

        if (!_resolverSet)
        {
            NativeLibrary.SetDllImportResolver(typeof(Bass).Assembly, (name, assembly, path) =>
            {
                if (name == "bass")
                    return NativeLibrary.Load(bassPath);
                return IntPtr.Zero;
            });
            _resolverSet = true;
        }

        try
        {
            if (!Bass.Init(-1, 44100, 0, IntPtr.Zero, IntPtr.Zero))
            {
                int error = Bass.ErrorGetCode();
                ModLog.Info("BASS_Init returned false. error=" + error);
                if (error != 14)
                    return false;
            }

            _mainHandle = 0;
            _nightDrumsHandle = 0;
        }
        catch (Exception ex) when (ex is BadImageFormatException or DllNotFoundException or EntryPointNotFoundException or SEHException)
        {
            ModLog.Error("Failed to initialize BASS", ex);
            Console.WriteLine("[PcDynamicMusic] Failed to initialize BASS: " + ex.GetType().Name + ". Falling back to original OGG music.");
            return false;
        }

        _initialized = true;
        ModLog.Info("BASS initialized. bassPath=" + bassPath + ", musicPath=" + _musicPath);
        return true;
    }

    public bool Play(MusicTune tune, string? levelKey)
    {
        TuneProfile? profile = GetTuneProfile(tune);
        if (profile == null)
            return false;

        Stop();
        if (!LoadMusicHandles())
            return false;

        _currentLevelKey = levelKey;
        bool resume = false;
        ResumePosition resumePosition = default;
        if (!string.IsNullOrEmpty(levelKey) && _resumePositions.TryGetValue(levelKey, out resumePosition))
        {
            resume = resumePosition.Tune == tune;
            _resumePositions.Remove(levelKey);
        }

        _currentTune = tune;
        _burstState = BurstState.Off;
        _drumsState = DrumsState.Off;
        _burstCounter = 0;
        _drumsCounter = 0;
        _queuedDrumOrder = uint.MaxValue;
        _active = true;
        _paused = false;

        if (profile.Scheme == BurstScheme.Night)
        {
            SetWholeSongVolume(_mainHandle, 1.0f);
            SetWholeSongVolume(_nightDrumsHandle, 0.0f);
            if (resume)
            {
                RestoreHandlePosition(_mainHandle, resumePosition.MainAnchorOrder, resumePosition.MainBytePosition, resumePosition.MainPackedOrder);
                RestoreHandlePosition(_nightDrumsHandle, resumePosition.NightDrumsAnchorOrder, resumePosition.NightDrumsBytePosition, resumePosition.NightPackedOrder);
            }
            else
            {
                SetOrder(_mainHandle, profile.StartOrder);
                SetOrder(_nightDrumsHandle, profile.NightDrumOrder);
            }
            _mainAnchorOrder = resume ? resumePosition.MainAnchorOrder : profile.StartOrder;
            _nightDrumsAnchorOrder = resume ? resumePosition.NightDrumsAnchorOrder : profile.NightDrumOrder;
            Bass.ChannelPlay(_mainHandle, false);
            Bass.ChannelPlay(_nightDrumsHandle, false);
        }
        else
        {
            if (resume)
                RestoreHandlePosition(_mainHandle, resumePosition.MainAnchorOrder, resumePosition.MainBytePosition, resumePosition.MainPackedOrder);
            else
                SetOrder(_mainHandle, profile.StartOrder);
            _mainAnchorOrder = resume ? resumePosition.MainAnchorOrder : profile.StartOrder;
            _nightDrumsAnchorOrder = profile.NightDrumOrder;
            ApplyChannelMix(profile, 0.0f, 0.0f);
            SetWholeSongVolume(_mainHandle, 1.0f);
            Bass.ChannelPlay(_mainHandle, false);
        }

        return true;
    }

    public void Stop()
    {
        string? levelKey = _currentLevelKey;
        if (_paused)
            SaveResumePosition(levelKey);
        else if (!string.IsNullOrEmpty(levelKey))
            _resumePositions.Remove(levelKey);

        FreeMusicHandle(ref _nightDrumsHandle);
        FreeMusicHandle(ref _mainHandle);

        _active = false;
        _paused = false;
        _currentTune = MusicTune.None;
        _burstState = BurstState.Off;
        _drumsState = DrumsState.Off;
        _burstCounter = 0;
        _drumsCounter = 0;
        _queuedDrumOrder = uint.MaxValue;
        _currentLevelKey = null;
        _mainAnchorOrder = 0;
        _nightDrumsAnchorOrder = 0;
    }

    public void SetLevelContext(string? levelKey)
    {
        if (!string.IsNullOrEmpty(levelKey))
            _currentLevelKey = levelKey;
    }

    public void SetPaused(bool paused)
    {
        if (!_active || _paused == paused)
            return;

        if (paused)
        {
            if (_mainHandle != 0)
                Bass.ChannelPause(_mainHandle);
            if (_nightDrumsHandle != 0)
                Bass.ChannelPause(_nightDrumsHandle);
        }
        else
        {
            if (_mainHandle != 0)
                Bass.ChannelPlay(_mainHandle, false);
            if (_currentTune == MusicTune.NightMoongrains && _nightDrumsHandle != 0)
                Bass.ChannelPlay(_nightDrumsHandle, false);
        }

        _paused = paused;
    }

    public void SetGlobalVolume(float volume)
    {
        _globalVolume = Clamp01(volume);
        RefreshCurrentMix();
    }

    public void Update(int zombiesOnScreen)
    {
        if (!_active || _paused)
            return;

        TuneProfile? profile = GetTuneProfile(_currentTune);
        if (profile == null)
            return;

        if (_burstCounter > 0)
            _burstCounter--;
        if (_drumsCounter > 0)
            _drumsCounter--;

        uint packedMainOrder = GetPackedOrder(_mainHandle);
        float fadeTrackVolume = 0.0f;
        float drumsVolume = 0.0f;
        float mainTrackVolume = 1.0f;

        switch (_burstState)
        {
            case BurstState.Off:
                if (zombiesOnScreen >= BurstEnterZombieCount)
                    StartBurst(packedMainOrder);
                break;

            case BurstState.Starting:
                if (profile.Scheme == BurstScheme.LayeredChannels)
                {
                    fadeTrackVolume = Animate(BurstFadeInTicks, _burstCounter, 0.0f, 1.0f);
                    if (_burstCounter == 100)
                    {
                        _drumsState = DrumsState.OnQueued;
                        _queuedDrumOrder = packedMainOrder;
                    }
                    else if (_burstCounter == 0)
                    {
                        _burstState = BurstState.On;
                        _burstCounter = BurstHoldTicks;
                    }
                }
                else
                {
                    if (_drumsState == DrumsState.Off)
                    {
                        _drumsState = DrumsState.OnQueued;
                        _queuedDrumOrder = packedMainOrder;
                        _burstCounter = BurstFadeInTicks;
                    }
                    else if (_drumsState == DrumsState.OnQueued)
                    {
                        _burstCounter = BurstFadeInTicks;
                    }
                    else
                    {
                        mainTrackVolume = Animate(NightMainFadeTicks, _burstCounter, 1.0f, 0.0f);
                        if (_burstCounter == 0)
                        {
                            _burstState = BurstState.On;
                            _burstCounter = BurstHoldTicks;
                        }
                    }
                }
                break;

            case BurstState.On:
                fadeTrackVolume = 1.0f;
                if (profile.Scheme == BurstScheme.Night)
                    mainTrackVolume = 0.0f;
                if (_burstCounter == 0 && zombiesOnScreen < BurstExitZombieCount)
                {
                    _burstState = BurstState.Finishing;
                    if (profile.Scheme == BurstScheme.LayeredChannels)
                    {
                        _burstCounter = BurstFadeOutTicks;
                        _drumsState = DrumsState.OffQueued;
                        _queuedDrumOrder = packedMainOrder;
                    }
                    else
                    {
                        _burstCounter = NightFadeOutTicks;
                        _drumsState = DrumsState.Fading;
                        _drumsCounter = BurstFadeOutTicks;
                    }
                }
                break;

            case BurstState.Finishing:
                if (profile.Scheme == BurstScheme.LayeredChannels)
                    fadeTrackVolume = Animate(BurstFadeOutTicks, _burstCounter, 1.0f, 0.0f);
                else
                    mainTrackVolume = Animate(NightMainFadeTicks, _burstCounter, 0.0f, 1.0f);
                if (_burstCounter == 0 && _drumsState == DrumsState.Off)
                    _burstState = BurstState.Off;
                break;
        }

        int orderMain = (int)(packedMainOrder & 0xFFFF);
        int orderDrum = (int)(_queuedDrumOrder & 0xFFFF);
        int nightJumpOrder = -1;

        switch (_drumsState)
        {
            case DrumsState.OnQueued:
                if (_queuedDrumOrder == uint.MaxValue || orderMain != orderDrum)
                {
                    drumsVolume = 1.0f;
                    _drumsState = DrumsState.On;
                    if (profile.Scheme == BurstScheme.Night)
                        nightJumpOrder = orderMain % 2 == 0 ? 76 : 77;
                }
                break;

            case DrumsState.On:
                drumsVolume = 1.0f;
                break;

            case DrumsState.OffQueued:
                drumsVolume = 1.0f;
                if (profile.Scheme == BurstScheme.LayeredChannels && orderMain != orderDrum)
                {
                    _drumsState = DrumsState.Fading;
                    _drumsCounter = DrumsFadeOutTicks;
                }
                break;

            case DrumsState.Fading:
                drumsVolume = profile.Scheme == BurstScheme.Night
                    ? Animate(BurstFadeOutTicks, _drumsCounter, 1.0f, 0.0f)
                    : Animate(DrumsFadeOutTicks, _drumsCounter, 1.0f, 0.0f);
                if (_drumsCounter == 0)
                    _drumsState = DrumsState.Off;
                break;
        }

        if (profile.Scheme == BurstScheme.LayeredChannels)
        {
            ApplyChannelMix(profile, drumsVolume, fadeTrackVolume);
            SetWholeSongVolume(_mainHandle, 1.0f);
        }
        else
        {
            SetWholeSongVolume(_mainHandle, mainTrackVolume);
            SetWholeSongVolume(_nightDrumsHandle, drumsVolume);
            if (nightJumpOrder >= 0)
            {
                SetOrder(_nightDrumsHandle, nightJumpOrder);
                _nightDrumsAnchorOrder = nightJumpOrder;
            }
        }
    }

    private void StartBurst(uint packedMainOrder)
    {
        if (_burstState != BurstState.Off)
            return;

        _burstState = BurstState.Starting;
        _burstCounter = BurstFadeInTicks;
        _queuedDrumOrder = packedMainOrder;
    }

    private void RefreshCurrentMix()
    {
        if (!_active)
            return;

        TuneProfile? profile = GetTuneProfile(_currentTune);
        if (profile == null)
            return;

        if (profile.Scheme == BurstScheme.LayeredChannels)
            Bass.ChannelSetAttribute(_mainHandle, Bass.AttribVol, _globalVolume);
        else
        {
            Bass.ChannelSetAttribute(_mainHandle, Bass.AttribVol, _globalVolume);
            Bass.ChannelSetAttribute(_nightDrumsHandle, Bass.AttribVol, _globalVolume);
        }
    }

    private bool LoadMusicHandles()
    {
        if (string.IsNullOrEmpty(_musicPath) || !File.Exists(_musicPath))
        {
            ModLog.Info("LoadMusicHandles missing music file: " + _musicPath);
            return false;
        }

        uint flags = Bass.SampleLoop | Bass.MusicRamp | Bass.MusicPrescan | Bass.Unicode;
        _mainHandle = Bass.MusicLoad(false, _musicPath, 0, 0, flags, 0);
        _nightDrumsHandle = Bass.MusicLoad(false, _musicPath, 0, 0, flags, 0);
        if (_mainHandle != 0 && _nightDrumsHandle != 0)
            return true;

        ModLog.Info("BASS_MusicLoad failed. mainHandle=" + _mainHandle + ", nightDrumsHandle=" + _nightDrumsHandle + ", error=" + Bass.ErrorGetCode());
        Stop();
        return false;
    }

    private void SaveResumePosition(string? levelKey)
    {
        if (string.IsNullOrEmpty(levelKey) || !_active || _currentTune == MusicTune.None || _mainHandle == 0)
            return;

        _resumePositions[levelKey] = new ResumePosition(
            _currentTune,
            _mainAnchorOrder,
            _nightDrumsAnchorOrder,
            GetBytePosition(_mainHandle),
            _nightDrumsHandle != 0 ? GetBytePosition(_nightDrumsHandle) : 0,
            GetPackedOrder(_mainHandle),
            _nightDrumsHandle != 0 ? GetPackedOrder(_nightDrumsHandle) : 0);
    }

    private static void FreeMusicHandle(ref int handle)
    {
        if (handle == 0)
            return;

        Bass.ChannelSetAttribute(handle, Bass.AttribVol, 0.0f);
        Bass.ChannelStop(handle);
        Bass.MusicFree(handle);
        handle = 0;
    }

    private void ApplyChannelMix(TuneProfile profile, float drumsVolume, float hihatsVolume)
    {
        for (int track = 0; track < TrackCount; track++)
        {
            float volume;
            if (track <= profile.MainEnd)
            {
                volume = 1.0f;
            }
            else
            {
                bool isDrums = track >= profile.DrumsStart && track <= profile.DrumsEnd;
                bool isHihats = (track >= profile.HihatsStart1 && track <= profile.HihatsEnd1) ||
                                (track >= profile.HihatsStart2 && track <= profile.HihatsEnd2);
                volume = isDrums ? drumsVolume : isHihats ? hihatsVolume : 0.0f;
            }

            Bass.ChannelSetAttribute(_mainHandle, Bass.AttribMusicVolChan + track, Clamp01(volume));
        }
    }

    private void SetWholeSongVolume(int handle, float volume)
    {
        if (handle != 0)
            Bass.ChannelSetAttribute(handle, Bass.AttribVol, Clamp01(volume) * _globalVolume);
    }

    private static uint GetPackedOrder(int handle)
    {
        if (handle == 0)
            return 0;

        ulong position = Bass.ChannelGetPosition(handle, Bass.PosMusicOrder);
        return position == ulong.MaxValue ? 0 : (uint)position;
    }

    private static ulong GetBytePosition(int handle)
    {
        if (handle == 0)
            return 0;

        ulong position = Bass.ChannelGetPosition(handle, Bass.PosByte);
        return position == ulong.MaxValue ? 0 : position;
    }

    private static void SetOrder(int handle, int order)
    {
        if (handle != 0)
            Bass.ChannelSetPosition(handle, (ulong)order, Bass.PosMusicOrder);
    }

    private static void SetPackedOrder(int handle, uint packedOrder)
    {
        if (handle != 0)
            Bass.ChannelSetPosition(handle, packedOrder, Bass.PosMusicOrder | Bass.MusicPosResetEx);
    }

    private static void RestoreHandlePosition(int handle, int anchorOrder, ulong bytePosition, uint fallbackPackedOrder)
    {
        if (handle == 0)
            return;

        Bass.ChannelSetAttribute(handle, Bass.AttribVol, 0.0f);
        Bass.ChannelSetPosition(handle, (ulong)anchorOrder, Bass.PosMusicOrder | Bass.MusicPosResetEx);
        if (bytePosition == 0)
            return;

        if (Bass.ChannelSetPosition(handle, bytePosition, Bass.PosByte | Bass.PosDecodeTo))
            return;

        if (Bass.ChannelSetPosition(handle, bytePosition, Bass.PosByte))
            return;

        SetPackedOrder(handle, fallbackPackedOrder);
    }

    private static float Animate(int duration, int counter, float from, float to)
    {
        if (duration <= 0)
            return to;

        float t = 1.0f - Clamp01(counter / (float)duration);
        return from + (to - from) * t;
    }

    private static float Clamp01(float value)
    {
        if (value < 0.0f)
            return 0.0f;
        if (value > 1.0f)
            return 1.0f;
        return value;
    }

    private static TuneProfile? GetTuneProfile(MusicTune tune)
    {
        return tune switch
        {
            MusicTune.DayGrasswalk => new TuneProfile(BurstScheme.LayeredChannels, 0x00, 23, 24, 26, 27, 27, -1, -1, -1),
            MusicTune.NightMoongrains => new TuneProfile(BurstScheme.Night, 0x30, 29, -1, -1, -1, -1, -1, -1, 0x5C),
            MusicTune.PoolWaterygraves => new TuneProfile(BurstScheme.LayeredChannels, 0x5E, 17, 18, 28, 18, 24, 29, 29, -1),
            MusicTune.FogRigormormist => new TuneProfile(BurstScheme.LayeredChannels, 0x7D, 15, 16, 22, 23, 23, -1, -1, -1),
            MusicTune.RoofGrazetheroof => new TuneProfile(BurstScheme.LayeredChannels, 0xB8, 17, 18, 20, 21, 21, -1, -1, -1),
            _ => null
        };
    }

    public static string? GetLevelKey(Music music)
    {
        return music.mApp == null ? null : GetLevelKey(music.mApp.mBoard);
    }

    public static string? GetLevelKey(Board board)
    {
        if (board == null)
            return null;

        int gameMode = board.mApp == null ? 0 : (int)board.mApp.mGameMode;
        int survivalStage = board.mChallenge == null ? -1 : board.mChallenge.mSurvivalStage;
        string challengeName = board.mChallenge == null ? string.Empty : board.mChallenge.mName ?? string.Empty;
        return string.Join("|",
            gameMode,
            board.mLevel,
            (int)board.mBackground,
            survivalStage,
            board.mBoardRandSeed,
            challengeName);
    }

    private static string NativeLibraryName => RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "bass.dll" : "libbass.so";
}

internal readonly record struct ResumePosition(
    MusicTune Tune,
    int MainAnchorOrder,
    int NightDrumsAnchorOrder,
    ulong MainBytePosition,
    ulong NightDrumsBytePosition,
    uint MainPackedOrder,
    uint NightPackedOrder);

internal sealed record TuneProfile(
    BurstScheme Scheme,
    int StartOrder,
    int MainEnd,
    int DrumsStart,
    int DrumsEnd,
    int HihatsStart1,
    int HihatsEnd1,
    int HihatsStart2,
    int HihatsEnd2,
    int NightDrumOrder);

internal enum BurstScheme
{
    LayeredChannels,
    Night
}

internal enum BurstState
{
    Off,
    Starting,
    On,
    Finishing
}

internal enum DrumsState
{
    Off,
    OnQueued,
    On,
    OffQueued,
    Fading
}

internal static class Bass
{
    public const uint SampleLoop = 4;
    public const uint MusicRamp = 0x200;
    public const uint MusicPrescan = 0x20000;
    public const uint Unicode = 0x80000000;
    public const int AttribVol = 2;
    public const int AttribMusicVolChan = 0x200;
    public const uint PosByte = 0;
    public const int PosMusicOrder = 1;
    public const uint PosDecodeTo = 0x20000000;
    public const uint MusicPosResetEx = 0x400000;

    [DllImport("bass", EntryPoint = "BASS_Init")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Init(int device, uint freq, uint flags, IntPtr win, IntPtr clsid);

    [DllImport("bass", EntryPoint = "BASS_ErrorGetCode")]
    public static extern int ErrorGetCode();

    [DllImport("bass", EntryPoint = "BASS_MusicLoad", CharSet = CharSet.Unicode)]
    public static extern int MusicLoad(
        [MarshalAs(UnmanagedType.Bool)] bool mem,
        string file,
        ulong offset,
        uint length,
        uint flags,
        uint freq);

    [DllImport("bass", EntryPoint = "BASS_MusicFree")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool MusicFree(int handle);

    [DllImport("bass", EntryPoint = "BASS_ChannelPlay")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ChannelPlay(int handle, [MarshalAs(UnmanagedType.Bool)] bool restart);

    [DllImport("bass", EntryPoint = "BASS_ChannelStop")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ChannelStop(int handle);

    [DllImport("bass", EntryPoint = "BASS_ChannelPause")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ChannelPause(int handle);

    [DllImport("bass", EntryPoint = "BASS_ChannelSetAttribute")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ChannelSetAttribute(int handle, int attrib, float value);

    [DllImport("bass", EntryPoint = "BASS_ChannelSetPosition")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ChannelSetPosition(int handle, ulong position, uint mode);

    [DllImport("bass", EntryPoint = "BASS_ChannelGetPosition")]
    public static extern ulong ChannelGetPosition(int handle, uint mode);
}
