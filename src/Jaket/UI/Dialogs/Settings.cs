namespace Jaket.UI.Dialogs;

using UnityEngine;
using UnityEngine.UI;

using Jaket.Assets;
using Jaket.Input;
using Jaket.UI.Lib;

using static Jaket.UI.Lib.Pal;

/// <summary> Dialog that is responsible for options and keybinds. </summary>
public class Settings : Fragment
{
    static PrefsManager pm => PrefsManager.Instance;

    #region options

    /// <summary> Identifier of the selected localization. </summary>
    public static string Locale
    {
        get => pm.GetString("jaket.locale", "en");
        set => pm.SetString("jaket.locale", value);
    }
    /// <summary> Color of the feedbacker: default, green or blue. </summary>
    public static int FeedColor
    {
        get => pm.GetInt("jaket.feed-color");
        set => pm.SetInt("jaket.feed-color", ((value % 3) + 3) % 3);
    }
    /// <summary> Color of the knuckleblaster: default, green or red. </summary>
    public static int KnklColor
    {
        get => pm.GetInt("jaket.knkl-color");
        set => pm.SetInt("jaket.knkl-color", ((value % 3) + 3) % 3);
    }
    /// <summary> Location of the chat: left, middle or right. </summary>
    public static int ChatLocation
    {
        get => pm.GetInt("jaket.chat-location");
        set => pm.SetInt("jaket.chat-location", ((value % 3) + 3) % 3);
    }
    /// <summary> Whether the hello message is disabled. </summary>
    public static bool SkipHelloMessage
    {
        get => pm.GetBool("jaket.skip-hello-message", false);
        set => pm.SetBool("jaket.skip-hello-message", value);
    }
    /// <summary> Whether the welcome message from developer is disabled. </summary>
    public static bool SkipWelcomeMessage
    {
        get => pm.GetBool("jaket.skip-welcome-message", false);
        set => pm.SetBool("jaket.skip-welcome-message", value);
    }
    /// <summary> Percentage volume of the Sam's voice. </summary>
    public static int Volume
    {
        get => pm.GetInt("jaket.tts.volume", 60);
        set
        {
            ModAssets.Mixer?.SetFloat("volume", value / 2f - 30f); // the value should be between -30 and 20 decibels
            pm.SetInt("jaket.tts.volume", value);
        }
    }
    /// <summary> Whether auto text-to-speech is enabled. </summary>
    public static bool AutoTTS
    {
        get => pm.GetBool("jaket.tts.auto");
        set => pm.SetBool("jaket.tts.auto", value);
    }

    #endregion

    /// <summary> Buttons that controls the language and colors of the feedbacker and knuckleblaster. </summary>
    private Button lang, feed, knkl, chat;
    /// <summary> Toggle controlling whether the hello message is skipped. </summary>
    private Toggle skipMsg;
    /// <summary> Content of the keybind list. </summary>
    private Bar keylist;

    /// <summary> Keybind that is being reassigned at the moment. </summary>
    public Keybind Rebinding;

    public Settings(Transform root) : base(root, "Settings", true)
    {
        Bar(400f, b =>
        {
            b.Setup(true);
            b.Text("#settings.general", 32f, 32);

            b.FillButton("#settings.reset", red, ResetGeneral);
            b.Separator();

            lang = b.TextButton("", callback: () =>
            {
                int idx = Bundle.Codes.IndexOf(Locale);
                if (idx < 0) idx = Bundle.Codes.IndexOf("en");
                Locale = Bundle.Codes[(idx + 1) % Bundle.Codes.Length];
                Rebuild();
            });

            feed = b.OffsetButton("FEEDBACKER", () =>
            {
                FeedColor++;
                Rebuild();
            });

            knkl = b.OffsetButton("KNUCKLEBLASTER", () =>
            {
                KnklColor++;
                Rebuild();
            });

            chat = b.OffsetButton("#settings.chatloc", () =>
            {
                ChatLocation++;
                Rebuild();
            });

            skipMsg = b.Toggle("#settings.skipmsg", b => SkipHelloMessage = b);
            b.TextButton("#settings.sprays", callback: () => UI.Sprays.Toggle());
        });
        Bar(552f, b =>
        {
            b.Setup(true);
            b.Text("#settings.controls", 32f, 32);

            b.FillButton("#settings.reset", red, ResetControls);
            b.Separator();

            b.Subbar(424f, s =>
            {
                s.Setup(false, 0f);
                keylist = Component<Bar>(s.ScrollV(664f, 384f).content.gameObject, b => b.Setup(true, 0f));
                s.Slider(keylist.transform);
            });
        });
        VersionBar();
    }

    public override void Toggle()
    {
        base.Toggle();
        UI.Hide(UI.LeftGroup, this, Rebuild);
    }

    public override void Rebuild()
    {
        static string Mode(int mode) => Bundle.Get(mode switch
        {
            0 => "settings.default",
            1 => "settings.green",
            2 => "settings.vanilla",
            _ => "lobby-tab.default"
        });

        int localeIdx = Bundle.Codes.IndexOf(Locale);
        if (localeIdx < 0 || localeIdx >= Bundle.Locales.Length) localeIdx = Bundle.Codes.IndexOf("en");
        lang.GetComponentInChildren<Text>().text = Bundle.Locales[localeIdx];
        feed.GetComponentInChildren<Text>().text = Mode(FeedColor);
        knkl.GetComponentInChildren<Text>().text = Mode(KnklColor);
        chat.GetComponentInChildren<Text>().text = Bundle.Parse($"[i]{ChatLocation switch { 0 => "▪▫▫▫▫", 1 => "▫▫▪▫▫", _ => "▫▫▫▫▪" }}");

        // update the alignment of the chat option
        chat.transform.GetChild(0).localPosition = Vector2.down;

        // update the toggle of the hello message
        skipMsg.SetIsOnWithoutNotify(SkipHelloMessage);
        skipMsg.colors = Builder.GetColor(SkipHelloMessage);

        // update the colors of the feedbacker and knuckleblaster
        Events.OnHandChange.Fire();

        keylist.Clear();
        Keybind.All.Each(bind => keylist.RebindButton(bind, () => Rebind(bind)));
    }

    #region load & reset

    /// <summary> Loads and applies all settings. </summary>
    public static void Load()
    {
        Keybind.All.Each(b => b.Load());
        Volume = Volume;
    }

    /// <summary> Resets options. </summary>
    private void ResetGeneral()
    {
        int loadedIdx = Bundle.Loaded >= 0 && Bundle.Loaded < Bundle.Codes.Length ? Bundle.Loaded : Bundle.Codes.IndexOf("en");
        Locale = Bundle.Codes[loadedIdx];
        pm.DeleteKey("jaket.feed-color");
        pm.DeleteKey("jaket.knkl-color");
        pm.DeleteKey("jaket.chat-location");
        pm.DeleteKey("jaket.skip-hello-message");
        Rebuild();
    }

    /// <summary> Resets keybinds. </summary>
    private void ResetControls()
    {
        Keybind.All.Each(b => b.Reset());
        Rebuild();
    }

    #endregion
    #region rebinding

    /// <summary> Starts the process of rebinding. </summary>
    public void Rebind(Keybind bind)
    {
        Rebinding = bind;
        Rebuild();
    }

    /// <summary> Checks whether any key is pressed. </summary>
    public void RebindUpdate()
    {
        var current = Event.current;
        if (current == null || Rebinding == null) return;
        if (current.type != EventType.KeyDown && current.type != EventType.MouseDown) return;

        if (current.type == EventType.MouseDown && Keybind.Dangerous.Any(b => b == Rebinding)) return;

        var bind = Rebinding;
        Rebinding = null;
        Events.Post(Rebuild);

        if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape) return;

        KeyCode key = KeyCode.None;
        if (current.type == EventType.KeyDown)
            key = current.keyCode;
        else if (current.button >= 0 && current.button <= 6)
            key = KeyCode.Mouse0 + current.button;

        if (key == KeyCode.None) return;

        bind.Rebind(key);
        bind.Save();
    }

    #endregion
}
