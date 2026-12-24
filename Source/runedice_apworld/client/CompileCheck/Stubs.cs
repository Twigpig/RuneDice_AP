// Minimal stubs of the BepInEx 6 / Il2CppInterop / UnityEngine API surface used by the plugin.
// Only for compile-checking the Archipelago side of the client without the game installed.

using System;
using System.Reflection;
using BepInEx.Logging;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x;
        public float y;
    }

    public struct Rect
    {
        public float x;
        public float y;
        public float width;
        public float height;

        public Rect(float x, float y, float width, float height)
        {
            this.x = x;
            this.y = y;
            this.width = width;
            this.height = height;
        }

        public bool Contains(Vector2 point) => true;
    }

    public class GUIStyle
    {
        public int fontSize { get; set; }
        public bool wordWrap { get; set; }
    }

    public class GUISkin
    {
        public GUIStyle label { get; } = new();
        public GUIStyle textField { get; } = new();
        public GUIStyle button { get; } = new();
        public GUIStyle box { get; } = new();
        public GUIStyle window { get; } = new();
    }

    public static class GUI
    {
        public static GUISkin skin { get; } = new();
        public static int depth { get; set; }

        public static void Box(Rect position, string text)
        {
        }

        public static void Label(Rect position, string text)
        {
        }

        public static string TextField(Rect position, string text, int maxLength) => text;
        public static string PasswordField(Rect position, string password, char maskChar, int maxLength) => password;
        public static bool Button(Rect position, string text) => false;
    }

    public enum CursorLockMode
    {
        None,
        Locked,
        Confined,
    }

    public static class Cursor
    {
        public static bool visible { get; set; }
        public static CursorLockMode lockState { get; set; }
    }

    public static class Screen
    {
        public static int width => 1920;
        public static int height => 1080;
    }

    public enum EventType
    {
        MouseDown = 0,
        MouseUp = 1,
        KeyDown = 4,
    }

    public enum KeyCode
    {
        None = 0,
        Backspace = 8,
        Tab = 9,
        Return = 13,
        Escape = 27,
        Delete = 127,
        KeypadEnter = 271,
        F8 = 289,
    }

    public class Event
    {
        public static Event current { get; } = new();
        public EventType type { get; set; }
        public KeyCode keyCode { get; set; }
        public char character { get; set; }
        public Vector2 mousePosition { get; set; }
        public void Use()
        {
        }
    }

    public class Object
    {
        public string name { get; set; } = "";
        public static T? FindObjectOfType<T>() where T : Object => null;
        public T? TryCast<T>() where T : Object => null;
    }

    public class GameObject : Object
    {
        public bool activeInHierarchy => true;
    }

    public class ScriptableObject : Object
    {
    }

    public static class Resources
    {
        public static T[] FindObjectsOfTypeAll<T>() where T : Object => Array.Empty<T>();
    }

    public class Component : Object
    {
        public GameObject gameObject { get; } = new();
        public IntPtr Pointer { get; }

        protected Component()
        {
        }

        protected Component(IntPtr pointer)
        {
            Pointer = pointer;
        }
    }

    public class Behaviour : Component
    {
        protected Behaviour(IntPtr pointer) : base(pointer)
        {
        }
    }

    public class MonoBehaviour : Behaviour
    {
        public MonoBehaviour(IntPtr pointer) : base(pointer)
        {
        }
    }
}

namespace Il2CppInterop.Runtime.Injection
{
    public static class ClassInjector
    {
        public static void RegisterTypeInIl2Cpp<T>() where T : UnityEngine.Object
        {
        }
    }
}

namespace BepInEx
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class BepInPlugin : Attribute
    {
        public BepInPlugin(string guid, string name, string version)
        {
        }
    }

    public abstract class BasePlugin
    {
        public ManualLogSource Log { get; } = new("stub");
        public Configuration.ConfigFile Config { get; } = new();

        public abstract void Load();

        public T AddComponent<T>() where T : UnityEngine.MonoBehaviour => null!;
    }
}

namespace BepInEx.Configuration
{
    public class ConfigFile
    {
        public ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description = "")
            => new(defaultValue);

        public void Save()
        {
        }
    }

    public class ConfigEntry<T>
    {
        public T Value { get; set; }

        public ConfigEntry(T value)
        {
            Value = value;
        }
    }
}

namespace BepInEx.Logging
{
    public class ManualLogSource
    {
        public ManualLogSource(string name)
        {
        }

        public void LogInfo(object data)
        {
        }

        public void LogWarning(object data)
        {
        }

        public void LogError(object data)
        {
        }
    }
}

namespace BepInEx.Unity.IL2CPP
{
    public static class IL2CPPChainloader
    {
    }
}

namespace HarmonyLib
{
    public class HarmonyMethod
    {
        public HarmonyMethod(MethodInfo method)
        {
        }
    }

    public class Harmony
    {
        public Harmony(string id)
        {
        }

        public void Patch(MethodBase original, HarmonyMethod? prefix = null, HarmonyMethod? postfix = null,
            HarmonyMethod? transpiler = null, HarmonyMethod? finalizer = null)
        {
        }
    }
}

namespace Il2CppZenject
{
    public class DiContainer
    {
        public T Resolve<T>() => default!;
    }

    public class ProjectContext
    {
        public static bool HasInstance => false;
        public static ProjectContext Instance { get; } = new();
        public DiContainer Container { get; } = new();
    }
}

namespace Il2CppRogue2048
{
    public enum EnemyID
    {
        GoblinWarrior,
    }

    public class BaseLockConditionConfig : UnityEngine.Object
    {
        public Guid? ID { get; set; }
    }

    public class MetaSaveDataDTO
    {
        public MetaLockersSaveDataDTO Lockers { get; set; } = new();
        public MetaUnitsSaveDataDTO Units { get; set; } = new();
        public MetaMiscDTO Misc { get; set; } = new();
        public MetaNavNodesSaveDataDTO Nodes { get; set; } = new();
    }

    public class MetaLockersSaveDataDTO
    {
        public string[] E { get; set; } = Array.Empty<string>();
    }

    public class MetaUnitsSaveDataDTO
    {
        public MetaUnitSaveDataDTO[] U { get; set; } = Array.Empty<MetaUnitSaveDataDTO>();
    }

    public class MetaUnitSaveDataDTO
    {
        public EnemyID ID { get; set; }
        public int Encounter { get; set; }
        public int Killed { get; set; }
        public int KilledHM { get; set; }
        public int RunKilled { get; set; }
        public int RunKilledHM { get; set; }
    }

    public class MetaMiscDTO
    {
        public MetaMiscItemDTO[] E { get; set; } = Array.Empty<MetaMiscItemDTO>();
        public int[] S { get; set; } = Array.Empty<int>();
    }

    public class MetaMiscItemDTO
    {
        public int V { get; set; }
        public int R { get; set; }
    }

    public class MetaNavNodesSaveDataDTO
    {
        public MetaBossNodeSaveDataDTO[] B { get; set; } = Array.Empty<MetaBossNodeSaveDataDTO>();
    }

    public class MetaBossNodeSaveDataDTO
    {
        public EnemyID ID { get; set; }
    }

    public class LockersMetaStorage
    {
        public int Count => 0;
        public bool Contains(string id) => false;
        public bool TryAdd(string id) => true;
    }

    public class MetaGameStorage
    {
        public LockersMetaStorage Lockers { get; set; } = new();
        public MetaSaveDataDTO PullData() => new();
    }

    public class SaveStorage
    {
        public bool TrySaveMetaData(MetaSaveDataDTO data) => true;
    }

    public class WalletStorage
    {
        public void Add(int coins)
        {
        }
    }

    public class Health
    {
        public int Max => 0;
        public int Value => 0;
        public void Increase(int amount)
        {
        }

        public void Decrease(int amount)
        {
        }

        public void IncreaseAdditionalMax(int newAddMax)
        {
        }
    }

    public enum CharacterClassType
    {
        None,
        Warrior,
        Rogue,
        Mage,
        Paladin,
        Druid,
        Bard,
        Necromancer,
        Archer,
        Field,
    }

    public class CharacterPresetConfig
    {
        public CharacterClassType ClassType { get; set; }
    }

    public class DiceConfig
    {
        public string name { get; set; } = "";
    }

    public class DiceStorage
    {
        public class Data
        {
            public DiceConfig Config { get; set; } = new();
            public int Value { get; set; }
            public int Count { get; set; }
        }

        public System.Collections.Generic.List<Data> _dice { get; set; } = new();

        public void Add(DiceConfig config, int value, int count = 1)
        {
        }

        public void Remove(DiceConfig config, int value, int count = 1)
        {
        }
    }

    public class RewardScreenUI : UnityEngine.Component
    {
        public int _rerollLimitCount { get; set; }
    }

    public class RunePickerUI : UnityEngine.Component
    {
        public int _rerollLimit { get; set; }
        public int _rerollLeft { get; set; }
    }

    public class RealRunePickerUI : UnityEngine.Component
    {
        public int _rerollLimit { get; set; }
        public int _rerollLeft { get; set; }
    }

    public class ShopService
    {
        public int RerollProductsCost => 0;
        public bool CanRerollProducts() => false;
        public void PurchaseRerollProducts()
        {
        }
    }

    public class ShopUI : UnityEngine.Component
    {
        public ShopService _shopService { get; set; } = new();
        public void Reroll()
        {
        }
    }

    public class PlayerStatsStorage
    {
        public Health Health { get; set; } = new();
        public CharacterPresetConfig PresetConfig { get; set; } = new();
    }

    public class MapSaveDataDTO
    {
        public int Location { get; set; }
    }

    public class MapStorage
    {
        public MapSaveDataDTO MapData { get; set; } = new();
    }

    public enum GameMode
    {
        Default,
        DefaultHardMode,
        Classic,
        ClassicHard,
        BossRush,
        Skirmish,
        Daily,
        DailyHard,
        Weekly,
        WeeklyHard,
    }

    public class NavigationStorage
    {
        public GameMode GetGameMode() => GameMode.Default;
    }

    public class RunStatisticsTracker
    {
        public bool IsVictory { get; set; }
        public void Stop(bool isVictory)
        {
        }
    }

    public class GameStorage
    {
        public NavigationStorage Navigation { get; set; } = new();
        public WalletStorage Wallet { get; set; } = new();
        public PlayerStatsStorage PlayerStats { get; set; } = new();
        public MapStorage Map { get; set; } = new();
        public DiceStorage Dice { get; set; } = new();
        public RunStatisticsTracker RunStats { get; set; } = new();
    }
}
