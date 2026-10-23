using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;
using ClientPlugin.Dlss;
using ClientPlugin.Settings;
using ClientPlugin.Settings.Elements;
using Sandbox.Graphics.GUI;

namespace ClientPlugin;

public class Config : INotifyPropertyChanged
{
    #region Options

    private AntiAliasingChoice antiAliasing = AntiAliasingChoice.Off;
    private DlssMode mode = DlssMode.Quality;
    private DlssModel model = DlssModel.LatestModel;
    private float sharpness = 0.5f;

    #endregion

    #region User interface

    public readonly string Title = "DLSS";

    internal static bool SuppressApply;

    [Separator("Anti-aliasing")]

    [Dropdown(visibleRows: 10, label: "Anti-aliasing",
        description: "Shared with Options → Graphics and FRS when that plugin is loaded. Only one upscaler can be selected.")]
    public AntiAliasingChoice AntiAliasing
    {
        get => antiAliasing;
        set
        {
            if (value == AntiAliasingChoice.DLSS && DenyDlss())
                value = AntiAliasingChoice.Off;
            SetField(ref antiAliasing, value);
        }
    }

    [XmlIgnore]
    public bool Enabled => antiAliasing == AntiAliasingChoice.DLSS;

    // Old configs stored <Enabled>true</Enabled>. XmlSerializer still calls this setter.
    [XmlElement("Enabled")]
    [Browsable(false)]
    public bool EnabledCompat
    {
        get => Enabled;
        set
        {
            if (value)
            {
                if (antiAliasing == AntiAliasingChoice.Off)
                    AntiAliasing = AntiAliasingChoice.DLSS;
            }
            else if (antiAliasing == AntiAliasingChoice.DLSS)
                AntiAliasing = AntiAliasingChoice.Off;
        }
    }

    [Separator("DLSS Super Resolution")]

    [Dropdown(
        description: "Quality trades internal resolution against image quality. DLAA stays at native resolution.")]
    public DlssMode Mode
    {
        get => mode;
        set => SetField(ref mode, value);
    }

    [Dropdown(description: "DLSS model. Latest Model uses transformer K; CNN F is the legacy option. " +
                           "NVIDIA App overrides do not apply to this unofficial title.")]
    public DlssModel Model
    {
        get => model;
        set => SetField(ref model, value);
    }

    [Slider(0f, 1f, 0.05f, label: "Sharpness",
        description: "Optional sharpening; transformer models may ignore it.")]
    public float Sharpness
    {
        get => sharpness;
        set => SetField(ref sharpness, value);
    }

    [Separator("Status")]

    [Button(label: "Show Status", description: "GPU, NGX support, resolutions, and Anomaly buffer status")]
    // ReSharper disable once UnusedMember.Global
    public static void ShowStatus()
    {
        string text;
        if (AnomalyRenderer.AllowDx11Device)
        {
            Dx11Bridge.Call("PrepareStatus");
            text = Dx11Bridge.StatusText;
        }
        else
            text = VulkanStatus.CurrentText;
        MyGuiSandbox.AddScreen(new StatusScreen(PluginStatusPage.RendererLine + "\n" + (text ?? "No diagnostic report available")));
    }

    static bool DenyDlss() =>
        AnomalyRenderer.AllowDx11Device
            ? Dx11Bridge.Call<bool>("DenyDlss")
            : PluginAa.DenyDlss;

    #endregion

    #region Property change notification boilerplate

    // Property notifications can run while Current is still being initialized.
    public static readonly Config Default = new();
    public static readonly Config Current = ConfigStorage.Load();

    public event PropertyChangedEventHandler PropertyChanged;

    protected virtual void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        if (propertyName == nameof(AntiAliasing) || propertyName == nameof(Mode) || propertyName == nameof(Model) ||
            propertyName == nameof(Sharpness))
        {
            DebugLog.Write("config " + propertyName + " aa=" + antiAliasing + " mode=" + mode +
                           " model=" + model + " sharpness=" + sharpness);
            Dx11Bridge.Call("NotifyConfigChanged");
        }
        if (propertyName == nameof(AntiAliasing) && !SuppressApply && Current != null)
        {
            if (AnomalyRenderer.AllowGuestWork) GameAntiAliasing.ApplyFromConfig();
            else Dx11Bridge.Call("ApplyFromConfig");
        }
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;

        field = value;
        OnPropertyChanged(propertyName);
    }

    #endregion
}
