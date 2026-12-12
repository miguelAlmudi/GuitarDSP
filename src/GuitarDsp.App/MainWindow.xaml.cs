using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Storage;
using Microsoft.Win32;
using NAudio.CoreAudioApi;

namespace GuitarDsp.App;

public partial class MainWindow : Window
{
    private LocalStore _store = null!;
    private AppState _state = new();
    private WasapiEngine? _engine;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private bool _loaded, _busy, _closing, _canClose, _dirty;
    private DateTime _lastSave = DateTime.UtcNow;

    public MainWindow() { InitializeComponent(); _timer.Tick += Tick; }
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        try {
            _store = new LocalStore(Environment.GetEnvironmentVariable("GUITARDSP_DATA_DIR"));
            bool firstRun = !File.Exists(Path.Combine(_store.Root, "state.json"));
            _store.SeedCab(Path.Combine(AppContext.BaseDirectory, "assets", "GuitarDSP-Cab-Demo.wav"));
            _store.SeedFactory(Path.Combine(AppContext.BaseDirectory, "assets", "factory"));
            _state = _store.Load();
            if (firstRun) _state.LastTone = new(Ir: "GuitarDSP-Cab-Demo.wav");
            ReloadDevices(); ReloadLibrary(); ReloadPresets();
            try { ApplyTone(_state.LastTone); } catch (Exception ex) { ShowError(ex); }
            DiagnosticsText.Text = "Biblioteca e presets: " + _store.Root + "\n" +
                "Entrada e saída devem ter a mesma taxa de amostragem. Modelos NAM devem aceitar essa taxa.\n" +
                "O período e o buffer informados pelo driver não são uma medição da latência entre entrada e saída.";
            if (_store.LoadWarning != null) StatusText.Text = _store.LoadWarning;
            _loaded = true; UpdateLabels(); _timer.Start();
        } catch (Exception ex) { ShowError(ex); StartButton.IsEnabled = false; }
    }

    private void ReloadDevices()
    {
        string? input = (InputBox.SelectedItem as DeviceChoice)?.Id ?? _state.LastAudio?.InputId;
        string? output = (OutputBox.SelectedItem as DeviceChoice)?.Id ?? _state.LastAudio?.OutputId;
        InputBox.ItemsSource = WasapiEngine.Devices(DataFlow.Capture);
        OutputBox.ItemsSource = WasapiEngine.Devices(DataFlow.Render);
        InputBox.SelectedItem = InputBox.Items.Cast<DeviceChoice>().FirstOrDefault(x => x.Id == input) ?? InputBox.Items.Cast<DeviceChoice>().FirstOrDefault();
        OutputBox.SelectedItem = OutputBox.Items.Cast<DeviceChoice>().FirstOrDefault(x => x.Id == output) ?? OutputBox.Items.Cast<DeviceChoice>().FirstOrDefault();
        ChannelBox.SelectedIndex = Math.Clamp(_state.LastAudio?.InputChannel ?? 0, 0, Math.Max(0, ChannelBox.Items.Count - 1));
        if (!_loaded && _state.LastAudio != null)
            BufferBox.SelectedItem = BufferBox.Items.Cast<ComboBoxItem>().FirstOrDefault(x => int.Parse((string)x.Tag, CultureInfo.InvariantCulture) == _state.LastAudio.RequestedFrames) ?? BufferBox.Items[0];
        if (InputBox.Items.Count == 0 || OutputBox.Items.Count == 0)
            StatusText.Text = "Nenhum dispositivo disponível. Conecte sua interface e clique em Atualizar.";
    }
    private void InputChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ChannelBox == null) return;
        int channels = (InputBox.SelectedItem as DeviceChoice)?.Channels ?? 0;
        ChannelBox.ItemsSource = Enumerable.Range(1, channels).Select(x => x.ToString()).ToArray();
        ChannelBox.SelectedIndex = channels > 0 ? 0 : -1;
    }
    private void RefreshDevices(object sender, RoutedEventArgs e) => Perform(ReloadDevices);
    private void ReloadLibrary()
    {
        ModelBox.ItemsSource = new[] { new LibraryItem("", "Drive básico · integrado") }.Concat(_store.List(false)).ToArray();
        IrBox.ItemsSource = new[] { new LibraryItem("", "Sem IR") }.Concat(_store.List(true)).ToArray();
        ModelBox.SelectedIndex = 0; IrBox.SelectedIndex = 0;
    }
    private void ReloadPresets()
    {
        PresetBox.ItemsSource = null; PresetBox.ItemsSource = _state.Presets.OrderBy(p => p.Name).ToArray();
        PresetBox.SelectedIndex = PresetBox.Items.Count > 0 ? 0 : -1;
    }
    private Tone CurrentTone() => new(
        NullIfEmpty((ModelBox.SelectedItem as LibraryItem)?.FileName), NullIfEmpty((IrBox.SelectedItem as LibraryItem)?.FileName),
        (float)GainSlider.Value, (float)MasterSlider.Value, AmpBypass.IsChecked == true, CabBypass.IsChecked == true, MuteBox.IsChecked == true,
        new(ChorusEnabled.IsChecked == true, (float)ChorusRate.Value, (float)ChorusDepth.Value, (float)ChorusMix.Value / 100,
            DelayEnabled.IsChecked == true, (float)DelayTime.Value, (float)DelayFeedback.Value / 100, (float)DelayMix.Value / 100,
            ReverbEnabled.IsChecked == true, (float)ReverbDecay.Value, (float)ReverbMix.Value / 100),
        new(EqEnabledBox.IsChecked == true, (float)BassKnob.Value, (float)MidKnob.Value, (float)TrebleKnob.Value,
            (float)PresenceKnob.Value, (float)DepthKnob.Value, (float)AmpVolumeKnob.Value, (float)BrightKnob.Value, (float)SagKnob.Value));
    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
    private AudioSettings? CurrentAudio() => InputBox.SelectedItem is DeviceChoice i && OutputBox.SelectedItem is DeviceChoice o && ChannelBox.SelectedIndex >= 0
        ? new(i.Id, o.Id, ChannelBox.SelectedIndex, int.Parse((string)((ComboBoxItem)BufferBox.SelectedItem).Tag, CultureInfo.InvariantCulture)) : null;
    private void ApplyTone(Tone tone)
    {
        LocalStore.ValidateTone(tone);
        if (tone.Model != null) _store.Resolve(tone.Model, false);
        if (tone.Ir != null) _store.Resolve(tone.Ir, true);
        var model = ModelBox.Items.Cast<LibraryItem>().FirstOrDefault(x => x.FileName == (tone.Model ?? ""))
            ?? throw new InvalidDataException("Modelo do preset não encontrado.");
        var ir = IrBox.Items.Cast<LibraryItem>().FirstOrDefault(x => x.FileName == (tone.Ir ?? ""))
            ?? throw new InvalidDataException("IR do preset não encontrado.");
        ModelBox.SelectedItem = model; IrBox.SelectedItem = ir;
        GainSlider.Value = tone.GainDb; MasterSlider.Value = tone.MasterDb;
        AmpBypass.IsChecked = tone.AmpBypass; CabBypass.IsChecked = tone.CabBypass;
        MuteBox.IsChecked = tone.Muted;
        var effects = tone.Effects ?? EffectSettings.Default;
        ChorusEnabled.IsChecked = effects.ChorusEnabled; ChorusRate.Value = effects.ChorusRateHz;
        ChorusDepth.Value = effects.ChorusDepthMs; ChorusMix.Value = effects.ChorusMix * 100;
        DelayEnabled.IsChecked = effects.DelayEnabled; DelayTime.Value = effects.DelayTimeMs;
        DelayFeedback.Value = effects.DelayFeedback * 100; DelayMix.Value = effects.DelayMix * 100;
        ReverbEnabled.IsChecked = effects.ReverbEnabled; ReverbDecay.Value = effects.ReverbDecaySeconds;
        ReverbMix.Value = effects.ReverbMix * 100;
        var amp = tone.Amp ?? AmpSettings.Default;
        EqEnabledBox.IsChecked = amp.EqEnabled;
        BassKnob.Value = amp.BassDb; MidKnob.Value = amp.MidDb; TrebleKnob.Value = amp.TrebleDb;
        PresenceKnob.Value = amp.PresenceDb; DepthKnob.Value = amp.DepthDb;
        AmpVolumeKnob.Value = amp.VolumeDb; BrightKnob.Value = amp.Bright; SagKnob.Value = amp.Sag;
        if (_loaded) UpdateLabels();
    }
    private async void ToggleMonitor(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (_engine != null) { await StopMonitor(); return; }
        SetBusy(true);
        try {
            var settings = CurrentAudio() ?? throw new InvalidOperationException("Selecione entrada, saída e canal.");
            var tone = CurrentTone(); Persist();
            StatusText.Text = "Preparando o motor e o driver…";
            _engine = new WasapiEngine();
            var report = await _engine.StartAsync(settings, tone.Model == null ? null : _store.Resolve(tone.Model, false),
                tone.Ir == null ? null : _store.Resolve(tone.Ir, true), tone.Controls);
            if (_closing) return;
            StatusText.Text = $"● MONITOR ATIVO · {report.SampleRate} Hz · {report.ModelNote}";
            DiagnosticsText.Text = $"Biblioteca: {_store.Root}\n\nENTRADA\n{Describe(report.Input, report.SampleRate)}\n\nSAÍDA\n{Describe(report.Output, report.SampleRate)}\n\n" +
                "Período, capacidade e StreamLatency são dados do driver. Latência total não medida.\n" +
                "Faltas na fila incluem silêncio inicial; crescimento contínuo indica instabilidade ou relógios diferentes.";
        } catch (Exception ex) { await StopMonitor(false); ShowError(ex); }
        finally { SetBusy(false); }
    }
    private static string Describe(EndpointReport r, int rate) => $"{r.Format}\n{r.Mode}\n" +
        $"Período: {r.PeriodFrames} frames ({1000.0 * r.PeriodFrames / rate:0.##} ms); capacidade: {r.BufferFrames} frames; StreamLatency: {r.ReportedStreamMs:0.##} ms\n" +
        $"Suporte: {r.SupportedPeriods}" + (r.FallbackReason == null ? "" : "\nMotivo do fallback: " + r.FallbackReason);
    private async Task StopMonitor(bool showStatus = true)
    {
        SetBusy(true); var engine = _engine; _engine = null;
        if (engine != null) await engine.DisposeAsync();
        InputMeter.Value = OutputMeter.Value = 0; InputDb.Text = OutputDb.Text = "−∞ dBFS";
        if (showStatus) StatusText.Text = "Monitor parado.";
        SetBusy(false);
    }
    private void SetBusy(bool busy)
    {
        _busy = busy; bool editing = !busy && _engine == null;
        AudioPanel.IsEnabled = RefreshButton.IsEnabled = ModelBox.IsEnabled = IrBox.IsEnabled =
            ImportModelButton.IsEnabled = ImportIrButton.IsEnabled = LoadPresetButton.IsEnabled = editing;
        StartButton.IsEnabled = !busy && !_closing;
        SavePresetButton.IsEnabled = DeletePresetButton.IsEnabled = !busy;
        GainSlider.IsEnabled = MasterSlider.IsEnabled = AmpBypass.IsEnabled = CabBypass.IsEnabled = MuteBox.IsEnabled = !busy;
        EffectsPanel.IsEnabled = !busy;
        StartButton.Content = _engine == null ? "INICIAR MONITOR" : "PARAR MONITOR";
        if (_loaded) UpdateLabels();
    }
    private void UpdateLabels()
    {
        bool builtIn = (ModelBox.SelectedItem as LibraryItem)?.FileName == "";
        bool bypass = AmpBypass.IsChecked == true;
        var support = AmpControlSupport.For(builtIn, bypass, EqEnabledBox.IsChecked == true);
        BassKnob.IsEnabled = MidKnob.IsEnabled = TrebleKnob.IsEnabled = PresenceKnob.IsEnabled = DepthKnob.IsEnabled = !_busy && support.Eq;
        AmpVolumeKnob.IsEnabled = !_busy && support.Volume;
        BrightKnob.IsEnabled = !_busy && support.Bright; SagKnob.IsEnabled = !_busy && support.Sag;
        EqEnabledBox.IsEnabled = !_busy && !bypass; ResetAmpButton.IsEnabled = !_busy && !bypass;
        string unavailable = bypass ? "BYPASS" : "EQ OFF";
        BassKnob.DisabledText = MidKnob.DisabledText = TrebleKnob.DisabledText = PresenceKnob.DisabledText = DepthKnob.DisabledText = unavailable;
        AmpVolumeKnob.DisabledText = "BYPASS"; BrightKnob.DisabledText = SagKnob.DisabledText = bypass ? "BYPASS" : "FIXO";
        AmpKindText.Text = bypass ? "AMP em bypass · Gain/Input e Master continuam ajustando os níveis."
            : builtIn ? "DRIVE BÁSICO · Bright e Sag atuam no algoritmo do app. Bass/Mid/Treble/Presence/Depth são EQ do GuitarDSP."
            : "CAPTURA NAM FIXA · EQ e Volume do GuitarDSP; não são os knobs originais do amplificador. Bright e Sag indisponíveis.";
    }
    private void SliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateControls();
    private void ControlsChanged(object sender, RoutedEventArgs e) => UpdateControls();
    private void UpdateControls()
    {
        if (!_loaded) return;
        UpdateLabels(); _engine?.SetControls(CurrentTone().Controls); _dirty = true;
    }
    private void LibraryChanged(object sender, SelectionChangedEventArgs e) { if (_loaded) { UpdateLabels(); _dirty = true; } }
    private void ResetAmpTone(object sender, RoutedEventArgs e)
    {
        BassKnob.Value = MidKnob.Value = TrebleKnob.Value = PresenceKnob.Value = DepthKnob.Value = 0;
        UpdateControls();
    }
    private async void Tick(object? sender, EventArgs e)
    {
        if (_closing || _busy) return;
        if (_engine is { } engine) {
            var stats = engine.GetStats();
            SetMeter(InputMeter, InputDb, stats.InputPeak); SetMeter(OutputMeter, OutputDb, stats.OutputPeak);
            StatsText.Text = $"Fila {stats.QueuedFrames} frames · faltas {stats.UnderflowFrames} · descartes {stats.DroppedFrames} · descontinuidades {stats.Discontinuities} · clips {stats.ClippedSamples} · maior bloco DSP {stats.WorstDspMs:0.00} ms";
            if (engine.FatalError is { } error) { await StopMonitor(false); StatusText.Text = "Monitor interrompido: " + error; }
        }
        if (_dirty && (DateTime.UtcNow - _lastSave).TotalSeconds > 1) Perform(Persist);
    }
    private static void SetMeter(ProgressBar bar, TextBlock text, float value)
    {
        double db = value > .00001f ? 20 * Math.Log10(value) : -100;
        bar.Value = Math.Clamp(db + 72, 0, 72); text.Text = db < -90 ? "−∞ dBFS" : $"{db:0.0} dBFS";
    }
    private async void ImportModel(object sender, RoutedEventArgs e) => await Import(false);
    private async void ImportIr(object sender, RoutedEventArgs e) => await Import(true);
    private async Task Import(bool cab)
    {
        var picker = new OpenFileDialog { Title = cab ? "Importar IR" : "Importar NAM", Filter = cab ? "IR WAV|*.wav" : "Modelo NAM|*.nam", Multiselect = true };
        if (picker.ShowDialog(this) != true) return;
        var tone = CurrentTone(); SetBusy(true);
        try {
            LibraryItem? last = null;
            foreach (var file in picker.FileNames) last = await Task.Run(() => _store.Import(file, cab));
            ReloadLibrary(); ApplyTone(tone);
            if (last != null) {
                var box = cab ? IrBox : ModelBox;
                box.SelectedItem = box.Items.Cast<LibraryItem>().Single(x => x.FileName == last.FileName);
            }
            Persist(); StatusText.Text = "Importação concluída. Arquivos copiados para a biblioteca local.";
        } catch (Exception ex) { ReloadLibrary(); Perform(() => ApplyTone(tone)); ShowError(ex); }
        finally { SetBusy(false); }
    }
    private void SavePreset(object sender, RoutedEventArgs e) => Perform(() => {
        string name = PresetName.Text.Trim();
        if (name.Length == 0) throw new InvalidOperationException("Digite um nome para o preset.");
        var existing = _state.Presets.FindIndex(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        var preset = new Preset(name, CurrentTone());
        if (existing >= 0) _state.Presets[existing] = preset; else _state.Presets.Add(preset);
        Persist(); ReloadPresets(); PresetBox.SelectedItem = preset; StatusText.Text = $"Preset salvo: {name}";
    });
    private void LoadPreset(object sender, RoutedEventArgs e) => Perform(() => {
        if (PresetBox.SelectedItem is not Preset preset) return;
        ApplyTone(preset.Tone); PresetName.Text = preset.Name; Persist(); StatusText.Text = $"Preset carregado: {preset.Name}";
    });
    private void DeletePreset(object sender, RoutedEventArgs e) => Perform(() => {
        if (PresetBox.SelectedItem is not Preset preset) return;
        _state.Presets.Remove(preset); Persist(); ReloadPresets(); StatusText.Text = "Preset excluído; áudio da biblioteca preservado.";
    });
    private void Persist()
    {
        _state.LastTone = CurrentTone(); _state.LastAudio = CurrentAudio(); _store.Save(_state);
        _dirty = false; _lastSave = DateTime.UtcNow;
    }
    private void Perform(Action action) { try { action(); } catch (Exception ex) { _dirty = false; ShowError(ex); } }
    private void ShowError(Exception ex) { StatusText.Text = "Erro: " + ex.Message; }
    internal void VerifyUiForSmoke()
    {
        if (!_loaded) throw new InvalidOperationException("A biblioteca não foi carregada.");
        var original = CurrentTone();
        ModelBox.SelectedIndex = 0; AmpBypass.IsChecked = false; EqEnabledBox.IsChecked = true;
        if (!BrightKnob.IsEnabled || !SagKnob.IsEnabled || !BassKnob.IsEnabled || !AmpVolumeKnob.IsEnabled)
            throw new InvalidOperationException("Controles do Drive básico não foram habilitados.");
        var bassPeer = (IRangeValueProvider)FrameworkElementAutomationPeer.CreatePeerForElement(BassKnob).GetPattern(PatternInterface.RangeValue)!;
        bassPeer.SetValue(4.5);
        if (CurrentTone().Amp?.BassDb != 4.5f) throw new InvalidOperationException("Potenciômetro inacessível por UI Automation.");
        BassKnob.ResetToDefault(); GainSlider.ResetToDefault();
        GainSlider.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(this)!, Environment.TickCount, Key.Up) { RoutedEvent = Keyboard.KeyDownEvent });
        if (GainSlider.Value != .5) throw new InvalidOperationException("Ajuste por teclado falhou.");
        GainSlider.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, 120) { RoutedEvent = Mouse.MouseWheelEvent });
        if (GainSlider.Value != 1) throw new InvalidOperationException("Ajuste por roda do mouse falhou.");
        GainSlider.ResetToDefault(); BrightKnob.Value = 6; SagKnob.Value = 4;
        ModelBox.SelectedItem = ModelBox.Items.Cast<LibraryItem>().Single(x => x.Name == "Fender Twin clean - Tim R");
        IrBox.SelectedItem = IrBox.Items.Cast<LibraryItem>().Single(x => x.Name == "Jester Emerald 4x12 - Patch 1");
        if (BrightKnob.IsEnabled || SagKnob.IsEnabled || !BassKnob.IsEnabled)
            throw new InvalidOperationException("Habilitação por tipo de AMP falhou.");
        var fixedPeer = (IRangeValueProvider)FrameworkElementAutomationPeer.CreatePeerForElement(BrightKnob).GetPattern(PatternInterface.RangeValue)!;
        bool refused = false; try { fixedPeer.SetValue(3); } catch (ElementNotEnabledException) { refused = true; }
        if (!refused) throw new InvalidOperationException("Controle indisponível aceitou uma alteração.");
        EqEnabledBox.IsChecked = false;
        if (BassKnob.IsEnabled || MidKnob.IsEnabled || TrebleKnob.IsEnabled || PresenceKnob.IsEnabled || DepthKnob.IsEnabled)
            throw new InvalidOperationException("EQ desligado deixou potenciômetros ativos.");
        EqEnabledBox.IsChecked = true; AmpBypass.IsChecked = true;
        if (BassKnob.IsEnabled || AmpVolumeKnob.IsEnabled || !GainSlider.IsEnabled || !MasterSlider.IsEnabled)
            throw new InvalidOperationException("Bypass não corresponde aos controles habilitados.");
        AmpBypass.IsChecked = false;
        BassKnob.Value = 3; MidKnob.Value = -2; TrebleKnob.Value = 4;
        PresenceKnob.Value = 1.5; DepthKnob.Value = -3; AmpVolumeKnob.Value = -2;
        ChorusEnabled.IsChecked = DelayEnabled.IsChecked = ReverbEnabled.IsChecked = true;
        ChorusRate.Value = 1.2; ChorusDepth.Value = 4; ChorusMix.Value = 37;
        DelayTime.Value = 420; DelayFeedback.Value = 45; DelayMix.Value = 24;
        ReverbDecay.Value = 2.4; ReverbMix.Value = 16;
        var selected = CurrentTone(); LocalStore.ValidateTone(selected);
        PresetName.Text = "UI smoke test"; SavePreset(this, new RoutedEventArgs());
        ChorusEnabled.IsChecked = DelayEnabled.IsChecked = ReverbEnabled.IsChecked = false;
        PresetBox.SelectedItem = PresetBox.Items.Cast<Preset>().Single(x => x.Name == "UI smoke test");
        LoadPreset(this, new RoutedEventArgs());
        if (CurrentTone() != selected || _store.Load().Presets.Single(x => x.Name == "UI smoke test").Tone != selected)
            throw new InvalidOperationException("O preset de efeitos não foi preservado pela interface.");
        ApplyTone(original);
        _state.Presets.RemoveAll(p => p.Name == "UI smoke test"); ReloadPresets(); Persist();
        StatusText.Text = "Pronto · potenciômetros, habilitação por modelo e presets verificados";
    }
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_canClose) return;
        e.Cancel = true;
        if (_closing) return;
        _closing = true; _timer.Stop();
        await StopMonitor(false);
        if (_loaded) Perform(Persist);
        _canClose = true; _ = Dispatcher.BeginInvoke(new Action(Close));
    }
}
