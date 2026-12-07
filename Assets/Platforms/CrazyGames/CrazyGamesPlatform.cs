using System;
using CrazyGames;
using UnityEngine;
using WordsBlocks.Platform;

/// <summary>
/// Реализация площадки через CrazyGames SDK. Лежит вне сборки WordsBlocks, потому что CrazySDK
/// компилируется в Assembly-CSharp. Регистрируется до загрузки сцены, но сам SDK инициализируется
/// позже — из GameController.Start (так рекомендует документация CrazyGames).
/// </summary>
public sealed class CrazyGamesPlatform : IGamePlatform
{
    private bool _inGameplay;

    public string Name => "CrazyGames";

    public string Locale
    {
        get
        {
            try
            {
                return CrazySDK.IsInitialized ? CrazySDK.User.SystemInfo?.locale : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[WordsBlocks] CrazySDK locale unavailable: {e.Message}");
                return null;
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        // true на crazygames.com, на localhost (WebGL) и в редакторе; false на мобильных сборках и чужих доменах.
        if (CrazySDK.IsAvailable) GamePlatform.Current = new CrazyGamesPlatform();
    }

    public void Init(Action onReady)
    {
        try
        {
            CrazySDK.Init(() => onReady());
        }
        catch (Exception e)
        {
            // Если SDK недоступен — играем без него, но игра должна запуститься.
            Debug.LogException(e);
            GamePlatform.Current = new DefaultPlatform();
            onReady();
        }
    }

    public void GameplayStart()
    {
        if (_inGameplay) return;
        _inGameplay = true;
        CrazySDK.Game.GameplayStart();
    }

    public void GameplayStop()
    {
        if (!_inGameplay) return;
        _inGameplay = false;
        CrazySDK.Game.GameplayStop();
    }

    public void HappyTime() => CrazySDK.Game.HappyTime();

    public void ShowMidgameAd(Action onDone)
    {
        // SDK сам ставит игру на паузу (timeScale = 0) и глушит звук на время рекламы.
        // Площадке сообщаем о перерыве в геймплее и возобновляем его после рекламы.
        var wasPlaying = _inGameplay;
        GameplayStop();
        var done = false;
        void Finish()
        {
            if (done) return;
            done = true;
            if (wasPlaying) GameplayStart();
            onDone();
        }

        try
        {
            CrazySDK.Ad.RequestAd(CrazyAdType.Midgame, null, error => Finish(), Finish);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Finish();
        }
    }

    public bool RewardedAvailable => true;

    public void ShowRewardedAd(Action<bool> onResult)
    {
        // Реклама посреди раунда — это перерыв: сообщаем площадке и возобновляем после.
        var wasPlaying = _inGameplay;
        GameplayStop();
        var done = false;
        void Finish(bool rewarded)
        {
            if (done) return;
            done = true;
            if (wasPlaying) GameplayStart();
            onResult(rewarded);
        }

        try
        {
            CrazySDK.Ad.RequestAd(CrazyAdType.Rewarded, null, error => Finish(false), () => Finish(true));
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Finish(false);
        }
    }

    public string GetString(string key, string defaultValue) => CrazySDK.Data.GetString(key, defaultValue);
    public void SetString(string key, string value) => CrazySDK.Data.SetString(key, value);
    public int GetInt(string key, int defaultValue) => CrazySDK.Data.GetInt(key, defaultValue);

    public void DeleteAllSaves()
    {
        CrazySDK.Data.DeleteAll();
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
    }
    public void SetInt(string key, int value) => CrazySDK.Data.SetInt(key, value);
}
