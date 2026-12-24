// Minimal stubs of the MelonLoader / Harmony / Il2CppInterop / game API surface used by the mod.
// Only for compile-checking the client without the game installed.

using System;
using System.Reflection;

namespace MelonLoader
{
    public class MelonLogger
    {
        public static void Msg(string message)
        {
        }

        public static void Warning(string message)
        {
        }

        public static void Error(string message)
        {
        }

        public sealed class Instance
        {
            public void Msg(string message)
            {
            }

            public void Warning(string message)
            {
            }

            public void Error(string message)
            {
            }
        }
    }

    public class MelonMod
    {
        public MelonLogger.Instance LoggerInstance { get; } = new();

        public virtual void OnInitializeMelon()
        {
        }

        public virtual void OnUpdate()
        {
        }

        public virtual void OnGUI()
        {
        }

        public virtual void OnDeinitializeMelon()
        {
        }

        public virtual void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
        }
    }

    public class MelonPreferences_Category
    {
        public MelonPreferences_Entry<T> CreateEntry<T>(string identifier, T defaultValue, string displayName = "",
            string description = "") => new(defaultValue);
    }

    public class MelonPreferences_Entry<T>
    {
        public T Value { get; set; }

        public MelonPreferences_Entry(T value)
        {
            Value = value;
        }
    }

    public static class MelonPreferences
    {
        public static MelonPreferences_Category CreateCategory(string identifier, string displayName = "")
            => new();

        public static void Save()
        {
        }
    }

    public static class MelonEvents
    {
        public static class OnUpdate
        {
            public static void Subscribe(Action action)
            {
            }
        }
    }

    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class MelonInfoAttribute : Attribute
    {
        public MelonInfoAttribute(Type type, string name, string version, string author, string? downloadLink = null)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class MelonGameAttribute : Attribute
    {
        public MelonGameAttribute(string developer, string gameName)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class MelonPlatformDomainAttribute : Attribute
    {
        public enum CompatibleDomains
        {
            Mono,
            IL2CPP,
        }

        public MelonPlatformDomainAttribute(CompatibleDomains domain)
        {
        }
    }
}

namespace UnityEngine
{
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
}

namespace HarmonyLib
{
    public class HarmonyMethod
    {
        public HarmonyMethod(MethodInfo method)
        {
        }
    }

    public static class HarmonyInstance
    {
        public static void Patch(MethodBase original, HarmonyMethod? prefix = null, HarmonyMethod? postfix = null,
            HarmonyMethod? transpiler = null, HarmonyMethod? finalizer = null)
        {
        }
    }
}

namespace UnityEngine
{
    public struct Vector2
    {
        public float x;
        public float y;

        public Vector2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }
    }

    public struct Color
    {
        public float r;
        public float g;
        public float b;
        public float a;

        public Color(float r, float g, float b, float a)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = a;
        }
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

    public class Object
    {
        public string name { get; set; } = "";
        public T? TryCast<T>() where T : Object => null;
        public static T Instantiate<T>(T original, Transform parent) where T : Object => original;
        public static void Destroy(Object obj)
        {
        }
    }

    public class GameObject : Object
    {
        public bool activeInHierarchy => true;
        public bool activeSelf => true;
        public Transform transform { get; } = new();
        public void SetActive(bool value)
        {
        }

        public T GetComponent<T>() where T : class, new() => new();
        public T GetComponentInChildren<T>(bool includeInactive = false) where T : class, new() => new();
        public T AddComponent<T>() where T : class, new() => new();
    }

    public class Component : Object
    {
        public GameObject gameObject { get; } = new();
        public Transform transform { get; } = new();
        public T GetComponent<T>() where T : class, new() => new();
        public T GetComponentInChildren<T>(bool includeInactive = false) where T : class, new() => new();
    }

    public class Transform : Component
    {
        public Transform parent { get; set; } = new();
        public int childCount => 0;
        public Transform GetChild(int index) => new();
        public Transform Find(string name) => new();
        public void SetAsLastSibling()
        {
        }

        public void SetSiblingIndex(int index)
        {
        }

        public int GetSiblingIndex() => 0;

        public void SetParent(Transform parent, bool worldPositionStays = true)
        {
            this.parent = parent;
        }
    }

    public class RectTransform : Transform
    {
        public Vector2 anchorMin { get; set; }
        public Vector2 anchorMax { get; set; }
        public Vector2 pivot { get; set; }
        public Vector2 anchoredPosition { get; set; }
        public Vector2 sizeDelta { get; set; }
    }

    public class ScriptableObject : Object
    {
    }

    public static class Resources
    {
        public static T[] FindObjectsOfTypeAll<T>() where T : Object => Array.Empty<T>();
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

    public class BaseLockConditionConfig : UnityEngine.Object
    {
        public Guid? ID { get; set; }
    }

    public class LockersMetaStorage
    {
        public int Count => 0;
        public bool Contains(string id) => false;
        public bool TryAdd(string id) => true;
    }

    public class MetaGameStorage
    {
        public MetaGameStorage()
        {
        }

        public LockersMetaStorage Lockers { get; set; } = new();
        public MetaSaveDataDTO PullData() => new();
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

    public class MapStorage
    {
        public MapSaveDataDTO MapData { get; set; } = new();
    }

    public class MapSaveDataDTO
    {
        public int Location { get; set; }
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

    public class MiscMetaStorage
    {
        public void AddValue(MiscMetaParameter parameter, int value)
        {
        }

        public void SetSingleValue(MiscMetaSingleParameter parameter, int value)
        {
        }
    }

    public enum MiscMetaParameter
    {
        GoldCollected,
        GoldSpentInShop,
        DamageDeal,
        DamageReceive,
        DiceMerged,
        AltarUsed,
        DiceUpgraded,
        RunesUsed,
    }

    public enum MiscMetaSingleParameter
    {
        MergeChain,
        HighestMergedDiceValue,
    }

    public class SaveStorage
    {
        public SaveStorage()
        {
        }

        public bool TrySaveMetaData(MetaSaveDataDTO data) => true;
    }

    public class IControllButton : UnityEngine.Object
    {
    }

    public class MenuButton : UnityEngine.Component
    {
        public Il2CppSystem.Action ClickedCallback { get; set; } = new();
        public void SetCallbacks(Il2CppSystem.Action clicked, Il2CppSystem.Action preClicked)
        {
        }
    }

    public class ButtonsGroupController
    {
        public void RegisterButton(IControllButton button, Il2CppSystem.Action callback, Il2CppSystem.Action? preClicked = null)
        {
        }
    }

    public class MainMenuUI : UnityEngine.Component
    {
        public MenuButton _almanacButton { get; set; } = new();
        public MenuButton _settingsButton { get; set; } = new();
        public MenuButton _quitButton { get; set; } = new();
        public ButtonsGroupController _buttonsController { get; set; } = new();
    }

    public class SettingsUI : UnityEngine.Component
    {
    }

    public class TMP_TextLocalizator : UnityEngine.Component
    {
        public bool enabled { get; set; }
    }
}

namespace Il2CppSystem
{
    public sealed class Action
    {
        private readonly System.Action? _action;

        public Action()
        {
        }

        public Action(System.Action action)
        {
            _action = action;
        }

        public void Invoke() => _action?.Invoke();
        public static implicit operator Action(System.Action action) => new(action);
    }
}

namespace Il2CppTMPro
{
    public enum TextAlignmentOptions
    {
        Left = 513,
        Center = 514,
        MidlineLeft = 4097,
    }

    public class TMP_Text : UnityEngine.Component
    {
        public string text { get; set; } = "";
        public float fontSize { get; set; }
        public TextAlignmentOptions alignment { get; set; }
        public bool enableWordWrapping { get; set; }
        public bool raycastTarget { get; set; }
    }
}

namespace UnityEngine.Events
{
    public sealed class UnityAction
    {
        private readonly Action _action;

        public UnityAction(Action action)
        {
            _action = action;
        }

        public void Invoke() => _action();
        public static implicit operator UnityAction(Action action) => new(action);
    }
}

namespace UnityEngine.UI
{
    public class Graphic : UnityEngine.Component
    {
        public bool raycastTarget { get; set; }
        public UnityEngine.Color color { get; set; }
    }

    public class Image : Graphic
    {
        public enum Type
        {
            Simple,
            Sliced,
        }

        public Type type { get; set; }
        public Sprite? sprite { get; set; }
    }

    public class Sprite : UnityEngine.Object
    {
    }

    public class Button : UnityEngine.Component
    {
        public Graphic? targetGraphic { get; set; }
        public Selectable.Transition transition { get; set; }
        public ButtonClickedEvent onClick { get; } = new();

        public class ButtonClickedEvent
        {
            public void AddListener(UnityEngine.Events.UnityAction action)
            {
            }
        }
    }

    public class Selectable : UnityEngine.Component
    {
        public enum Transition
        {
            None,
            ColorTint,
        }
    }

    public static class LayoutRebuilder
    {
        public static void ForceRebuildLayoutImmediate(RectTransform rectTransform)
        {
        }
    }
}
