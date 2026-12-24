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
using GuitarDsp.Core.Tuning;
using System.Diagnostics;
using System.Windows.Media;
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
    private DateTime _lastDiagnosticLog = DateTime.UtcNow;
    private bool _tunerActive;
    private double _tunerFrequency;
    private long _tunerTimestamp;
    private sealed record StringChoice(int Index, string Text) { public override string ToString() => Text; }

    public MainWindow() { InitializeComponent(); _timer.Tick += Tick; }
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        try {
            _store = new LocalStore(Environment.GetEnvironmentVariable("GUITARDSP_DATA_DIR"));
            bool firstRun = !File.Exists(Path.Combine(_store.Root, "state.json"));
            _store.SeedCab(Path.Combine(AppContext.BaseDirectory, "assets", "GuitarDSP-Cab-Demo.wav"));
            _store.SeedFactory(Path.Combine(AppContext.BaseDirectory, "assets", "factory"));
            _state = _store.Load();
            InitializeInputs();InitializePedals();InitializePresetFilters();
            _store.SeedFactoryPresets(_state, Path.Combine(AppContext.BaseDirectory, "assets", "factory"));
            var tuner = _state.Tuner ?? new TunerPreferences();
            TuningBox.ItemsSource = TuningCatalog.All;
            TunerA4Box.ItemsSource = Enumerable.Range(430,21).ToArray();
            TuningBox.SelectedItem = TuningCatalog.Get(tuner.TuningId);
            TunerA4Box.SelectedItem = tuner.ReferenceA4; TunerMuteBox.IsChecked = tuner.MuteWhileTuning;
            if (firstRun) _state.LastTone = new(Ir: "GuitarDSP-Cab-Demo.wav");
            ReloadDevices(); ReloadLibrary(); ReloadPresets();
            try { ApplyTone(_state.LastTone); RestorePresetSelection(); } catch (Exception ex) { ShowError(ex); }
            DiagnosticsText.Text = "Biblioteca e presets: " + _store.Root + "\n" +
                "Conversão automática entre as taxas da entrada, do modelo e da saída. Logs: " + Path.Combine(_store.Root, "Logs") + "\n" +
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
        if (!_loaded && _state.LastAudio != null)
            SafetyBufferBox.SelectedItem = SafetyBufferBox.Items.Cast<ComboBoxItem>().FirstOrDefault(x => int.Parse((string)x.Tag, CultureInfo.InvariantCulture) == _state.LastAudio.SafetyBufferMs) ?? SafetyBufferBox.Items[1];
        if(!_loaded)LiveResponseBox.IsChecked=_state.LastAudio?.LiveResponse==true;
        ReloadSend();
        UpdateDeviceHints();
        if (InputBox.Items.Count == 0 || OutputBox.Items.Count == 0)
            StatusText.Text = "Nenhum dispositivo disponível. Conecte sua interface e clique em Atualizar.";
    }
    private void InputChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ChannelBox == null) return;
        int channels = (InputBox.SelectedItem as DeviceChoice)?.Channels ?? 0;
        ChannelBox.ItemsSource = Enumerable.Range(1, channels).Select(x => x.ToString()).ToArray();
        ChannelBox.SelectedIndex = channels > 0 ? 0 : -1;
        UpdateDeviceHints();
    }
    private void RefreshDevices(object sender, RoutedEventArgs e) => Perform(ReloadDevices);
    private void ReloadLibrary()
    {
        ModelBox.ItemsSource = new[] { new LibraryItem("", "Drive básico · integrado", SuggestedUse: ToneUseGuide.Versatile) }.Concat(_store.List(false)).ToArray();
        IrBox.ItemsSource = new[] { new LibraryItem("", "Sem IR", IsCabinet: true) }.Concat(_store.List(true)).ToArray();
        ModelBox.SelectedIndex = 0; IrBox.SelectedIndex = 0;
        _ampEntries=ModelBox.Items.Cast<LibraryItem>().Select(BrowserItem).ToArray();
        _cabEntries=IrBox.Items.Cast<LibraryItem>().Select(BrowserItem).ToArray();RefreshLibraryButtons();
    }
    private void ReloadPresets()
    {
        string? selected=(PresetBox.SelectedItem as PresetOption)?.Name ?? _activePresetName;
        _allPresetOptions=_state.Presets.OrderBy(p=>p.Name).Select(p=>new PresetOption(p,_store.ClassifyPreset(p))).ToArray();
        var filter=CurrentPresetFilters();
        PresetBox.ItemsSource=_allPresetOptions.Where(p=>filter.Matches(p.SuggestedUse)).ToArray();
        _presetEntries=PresetBox.Items.Cast<PresetOption>().Select(BrowserPreset).ToArray();
        PresetBox.SelectedItem=PresetBox.Items.Cast<PresetOption>().FirstOrDefault(p=>p.Name==selected);
        PresetFilterCount.Text=$"{PresetBox.Items.Count}/{_state.Presets.Count} presets";
        UpdatePresetDisplay();
    }

    private Tone CurrentTone() => new(
        NullIfEmpty((ModelBox.SelectedItem as LibraryItem)?.FileName), NullIfEmpty((IrBox.SelectedItem as LibraryItem)?.FileName),
        (float)GainSlider.Value, (float)MasterSlider.Value, AmpBypass.IsChecked == true, CabBypass.IsChecked == true, MuteBox.IsChecked == true,
        new(ChorusEnabled.IsChecked == true, (float)ChorusRate.Value, (float)ChorusDepth.Value, (float)ChorusMix.Value / 100,
            DelayEnabled.IsChecked == true, (float)DelayTime.Value, (float)DelayFeedback.Value / 100, (float)DelayMix.Value / 100,
            ReverbEnabled.IsChecked == true, (float)ReverbDecay.Value, (float)ReverbMix.Value / 100),
        new(EqEnabledBox.IsChecked == true, (float)BassKnob.Value, (float)MidKnob.Value, (float)TrebleKnob.Value,
            (float)PresenceKnob.Value, (float)DepthKnob.Value, (float)AmpVolumeKnob.Value, (float)BrightKnob.Value, (float)SagKnob.Value),
        new(GateEnabled.IsChecked == true, (float)GateThreshold.Value, (float)GateRelease.Value), CurrentPedals());
    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
    private AudioSettings? CurrentAudio() => InputBox.SelectedItem is DeviceChoice i && OutputBox.SelectedItem is DeviceChoice o && ChannelBox.SelectedIndex >= 0
        ? new(i.Id, o.Id, ChannelBox.SelectedIndex, int.Parse((string)((ComboBoxItem)BufferBox.SelectedItem).Tag, CultureInfo.InvariantCulture),
            int.Parse((string)((ComboBoxItem)SafetyBufferBox.SelectedItem).Tag, CultureInfo.InvariantCulture),LiveResponseBox.IsChecked==true) : null;
    private void ApplyTone(Tone tone)
    {
        LocalStore.ValidateTone(tone);
        if (tone.Model != null) _store.Resolve(tone.Model, false);
        if (tone.Ir != null) _store.Resolve(tone.Ir, true);
        var model = ModelBox.Items.Cast<LibraryItem>().FirstOrDefault(x => x.FileName == (tone.Model ?? ""))
            ?? throw new InvalidDataException("Modelo do preset não encontrado.");
        var ir = IrBox.Items.Cast<LibraryItem>().FirstOrDefault(x => x.FileName == (tone.Ir ?? ""))
            ?? throw new InvalidDataException("IR do preset não encontrado.");
        _applyingTone=true;
        try {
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
            var gate = tone.Gate ?? NoiseGateSettings.Default;
            GateEnabled.IsChecked = gate.Enabled; GateThreshold.Value = gate.ThresholdDb; GateRelease.Value = gate.ReleaseMs;
            ApplyPedals(tone.Pedals);
        } finally { _applyingTone=false; }
        if (_loaded) UpdateLabels();
    }
    private async void ToggleMonitor(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (_engine != null) { await StopMonitor(); return; }
        SetBusy(true);
        try {
            await StartMonitorAsync();
        } catch (Exception ex) { await StopMonitor(false); ShowError(ex); }
        finally { SetBusy(false); }
    }
    private async Task StartMonitorAsync()
    {
        var settings = CurrentAudio() ?? throw new InvalidOperationException("Selecione entrada, saída e canal.");
        if(_looper!=null){try{await EnsureLoopOutputAsync();}catch(Exception ex){_recorderWindow?.SetMessage("Saída do recorder indisponível: "+ex.Message);}}
        var tone = CurrentTone(); Persist();
        Log($"START input={(InputBox.SelectedItem as DeviceChoice)}; output={(OutputBox.SelectedItem as DeviceChoice)}; requested={settings.RequestedFrames}; reserve={settings.SafetyBufferMs}ms; liveResponse={settings.LiveResponse}; model={tone.Model}; ir={tone.Ir}");
        StatusText.Text = "Preparando o motor e o driver…";
        _lastDiagnosticLog = DateTime.UtcNow;
        _engine = new WasapiEngine();
        _engine.SetTunerEnabled(_tunerActive);
        var report = await _engine.StartAsync(settings, tone.Model == null ? null : _store.Resolve(tone.Model, false),
            tone.Ir == null ? null : _store.Resolve(tone.Ir, true), MonitorControls());
        if (_closing) return;
        _monitorReport=report;
        StartSend(settings,report);
        AttachLooperToMonitor();
        StatusText.Text = $"● MONITOR ATIVO · {report.InputSampleRate} → DSP {report.SampleRate} → {report.OutputSampleRate} Hz · reserva {report.SafetyBufferMs} ms · {report.ModelNote}";
        ActualBufferText.Text = $"Período real: entrada {report.Input.PeriodFrames} frames ({1000.0*report.Input.PeriodFrames/report.InputSampleRate:0.##} ms) · saída {report.Output.PeriodFrames} frames ({1000.0*report.Output.PeriodFrames/report.OutputSampleRate:0.##} ms) · reserva adicional do app {report.SafetyBufferMs} ms.";
        DiagnosticsText.Text = $"Biblioteca: {_store.Root}\nLogs: {Path.Combine(_store.Root, "Logs")}\n\nENTRADA\n{Describe(report.Input, report.InputSampleRate)}\n\nSAÍDA\n{Describe(report.Output, report.OutputSampleRate)}\n\nDSP: {report.SampleRate} Hz; conversão FIR automática e correção suave de relógios independentes.\n" +
            "Período, capacidade e StreamLatency são dados do driver. Latência total não medida.\n" +
            "Faltas/descartes crescentes indicam instabilidade. Eventos atrasados são atendidos por consulta periódica; não encerram o monitor sozinhos.";
        DiagnosticsText.Text += $"\nReserva adicional do app: {report.SafetyBufferMs} ms (não é latência total medida).";
        DiagnosticsText.Text += $"\nAlvos iniciais das filas: entrada {report.CaptureTargetFrames} frames; wet pronto {report.WetTargetFrames} frames; saída {report.RenderTargetFrames} frames. A proteção de saída aumenta automaticamente se necessário; veja os valores atuais abaixo.";
        DiagnosticsText.Text += $"\nAgendamento: {report.SchedulingNote}.";
        Log("READY " + DiagnosticsText.Text.Replace('\n', ' '));
    }
    private static string Describe(EndpointReport r, int rate) => $"{r.Format}\n{r.Mode}\n" +
        $"Período: {r.PeriodFrames} frames ({1000.0 * r.PeriodFrames / rate:0.##} ms); capacidade: {r.BufferFrames} frames; StreamLatency: {r.ReportedStreamMs:0.##} ms\n" +
        $"Suporte: {r.SupportedPeriods}" + (r.FallbackReason == null ? "" : "\nMotivo do fallback: " + r.FallbackReason);
    private async Task StopMonitor(bool showStatus = true)
    {
        _engine?.SetLooper(null);_looper?.SetSourceAvailable(false);
        ResetPitchGesture();ResetWahGesture();ResetDropGesture();
        SetBusy(true); var engine = _engine; _engine = null; _monitorReport=null;
        engine?.SetSend(null);
        if (engine != null) await engine.DisposeAsync();
        await StopSend();
        InputMeter.Value = OutputMeter.Value = 0; InputDb.Text = OutputDb.Text = "−∞ dBFS";
        GateStateText.Text = GateEnabled.IsChecked == true ? "PRONTO" : "BYPASS";
        if (showStatus) { StatusText.Text = "Monitor parado pelo botão."; Log("STOP solicitado pelo botão; " + StatsText.Text + "; " + PerformanceText.Text); }
        SetBusy(false);
    }
    private void SetBusy(bool busy)
    {
        _busy = busy; SendEnabled.IsEnabled=SendBox.IsEnabled=!busy && _engine==null; bool editing = !busy && !_recorderOutputBusy && _engine == null;
        AudioPanel.IsEnabled = RefreshButton.IsEnabled = ModelBox.IsEnabled = IrBox.IsEnabled =
            ImportModelButton.IsEnabled = ImportIrButton.IsEnabled = editing;
        AmpBrowseButton.IsEnabled=CabBrowseButton.IsEnabled=editing;
        PresetBox.IsEnabled=PresetName.IsEnabled=PresetCategoryBox.IsEnabled=PresetFilterPanel.IsEnabled=!busy;
        UpdatePresetDisplay();
        StartButton.IsEnabled = !busy && !_recorderOutputBusy && !_closing;
        TunerToggleButton.IsEnabled = TunerPanel.IsEnabled = !busy && !_closing;
        SavePresetButton.IsEnabled = DeletePresetButton.IsEnabled = !busy;
        GainSlider.IsEnabled = MasterSlider.IsEnabled = AmpBypass.IsEnabled = CabBypass.IsEnabled = MuteBox.IsEnabled = !busy;

        GatePanel.IsEnabled = PedalPanel.IsEnabled = ModulationPanel.IsEnabled = !busy;
        StartButton.Content = _engine == null ? "INICIAR MONITOR" : "PARAR MONITOR";
        if (_loaded) UpdateLabels();
    }
    private void UpdateLabels()
    {
        UpdatePedalLabels();
        if(_engine==null)UpdateProcessingDisplay();
        GateThreshold.IsEnabled = GateRelease.IsEnabled = !_busy && GateEnabled.IsChecked == true;
        GateThreshold.DisabledText = GateRelease.DisabledText = "BYPASS";
        if (_engine == null) GateStateText.Text = GateEnabled.IsChecked == true ? "PRONTO" : "BYPASS";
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
            : (ModelBox.SelectedItem as LibraryItem)?.Details?.Contains("EXPERIMENTAL", StringComparison.Ordinal) == true
                ? "NAM EXPERIMENTAL · síntese própria, sem captura de hardware. EQ/Volume do app; Bright e Sag indisponíveis."
                : "MODELO NAM FIXO · EQ e Volume do GuitarDSP; não são os knobs originais do amplificador. Bright e Sag indisponíveis.";
    }
    private void SliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateControls();
    private void ControlsChanged(object sender, RoutedEventArgs e) => UpdateControls();
    private void UpdateControls()
    {
        if (!_loaded || _updatingDigitalTuning || _applyingTone) return;
        UpdateLabels(); _engine?.SetControls(MonitorControls()); _dirty = true; UpdatePresetDisplay();
    }
    private void LibraryChanged(object sender, SelectionChangedEventArgs e) { RefreshLibraryButtons();if (_loaded && !_applyingTone) { UpdateLabels(); _dirty = true; UpdatePresetDisplay(); } }
    private void ResetAmpTone(object sender, RoutedEventArgs e)
    {
        BassKnob.Value = MidKnob.Value = TrebleKnob.Value = PresenceKnob.Value = DepthKnob.Value = 0;
        UpdateControls();
    }
    private async void Tick(object? sender, EventArgs e)
    {
        if (_closing || _busy) return;
        if (_engine is { } engine) {
            RefreshSend();
            var stats = engine.GetStats();
            UpdateProcessingDisplay(stats);
            SetMeter(InputMeter, InputDb, stats.InputPeak); SetMeter(OutputMeter, OutputDb, stats.OutputPeak);
            StatsText.Text = $"Entrada {stats.QueuedFrames} / alvo {stats.CaptureTargetFrames} frames · wet pronto {stats.WetQueuedFrames}/{stats.WetTargetFrames} · saída {stats.OutputPaddingFrames} / alvo {stats.RenderTargetFrames} frames · faltas {stats.UnderflowFrames} · descartes {stats.DroppedFrames} · saída esvaziou {stats.RenderStarvations} · descontinuidades {stats.Discontinuities} · clips {stats.ClippedSamples}";
            PerformanceText.Text = $"DSP médio {stats.DspLoadPercent:0.0}% do tempo de áudio gerado (não é CPU total) · correção {stats.DriftPpm:0} ppm · frames IN {stats.CapturedFrames} / OUT {stats.RenderedFrames}";
            PerformanceText.Text += $" · maior bloco {stats.WorstDspMs:0.00} ms · proteção ampliada {stats.ProtectionIncreases} · esperas de captura {stats.CaptureWaits}";
            PerformanceText.Text += $" · maior intervalo {stats.WorstServiceMs:0.00} ms · maior pacote {stats.WorstRenderMs:0.00} ms";
            if (stats.DspLoadPercent > 85) PerformanceText.Text += " · POUCA MARGEM DE PROCESSAMENTO";
            if ((DateTime.UtcNow - _lastDiagnosticLog).TotalSeconds >= 10) {
                Log("STATS " + StatsText.Text + "; " + PerformanceText.Text); _lastDiagnosticLog = DateTime.UtcNow;
            }
            GateStateText.Text = GateEnabled.IsChecked != true ? "BYPASS" : stats.GateReductionDb > 20 ? "FECHADO" : stats.GateReductionDb > 1 ? "FECHANDO" : "ABERTO";
            GateReductionText.Text = $"{stats.GateReductionDb:0.0} dB de redução";
            if (engine.FatalError is { } error) {
                Log("FAULT " + (engine.FailureDetails ?? error) + "; " + StatsText.Text);
                await StopMonitor(false);
                StatusText.Text = "Monitor interrompido: " + error;
                DiagnosticsText.Text += "\n\nÚLTIMA INTERRUPÇÃO: " + error;
            }
        }
        UpdateTunerReading();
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
        var preset = new Preset(name, CurrentTone(),CurrentPresetCategory(),existing>=0?_state.Presets[existing].Notes:null);
        if (existing >= 0) _state.Presets[existing] = preset; else _state.Presets.Add(preset);
        _activePresetName=name;_loadedPresetTone=CurrentTone();_loadedPresetCategoryIndex=PresetCategoryBox.SelectedIndex;
        Persist(); ReloadPresets(); PresetBox.SelectedItem = PresetBox.Items.Cast<PresetOption>().FirstOrDefault(p => p.Preset == preset); UpdatePresetDisplay(); StatusText.Text = $"Preset salvo: {name}";
    });
    private async void LoadPreset(object sender, RoutedEventArgs e)
    {
        if(PresetBox.SelectedItem is PresetOption option)await BeginPresetChange(option);
    }
    private void DeletePreset(object sender, RoutedEventArgs e) => Perform(() => {
        if (PresetBox.SelectedItem is not PresetOption option) return;
        var preset = option.Preset;
        _state.Presets.Remove(preset);
        if(_activePresetName==preset.Name){_activePresetName=null;_loadedPresetTone=null;}
        Persist(); ReloadPresets(); StatusText.Text = "Preset excluído; áudio da biblioteca preservado.";
    });
    private void Persist()
    {
        _state.PresetFilters=CurrentPresetFilters();
        _state.LastPresetName=_activePresetName;
        _state.Tuner = CurrentTunerPreferences();
        _state.WetDeviceId=SendEnabled.IsChecked==true ? (SendBox.SelectedItem as DeviceChoice)?.Id ?? _state.WetDeviceId : null;
        _state.PedalKeys = CurrentPedalKeys();
        _state.LastTone = CurrentTone(); _state.LastAudio = CurrentAudio(); _store.Save(_state);
        _dirty = false; _lastSave = DateTime.UtcNow;
    }
    private void Perform(Action action) { try { action(); } catch (Exception ex) { _dirty = false; ShowError(ex); } }
    private void Log(string message) { if (_store != null) SessionLog.Write(_store.Root, message); }
    private void ShowError(Exception ex) { StatusText.Text = "Erro: " + ex.Message; Log("ERROR " + ex); }
    private TunerPreferences CurrentTunerPreferences() => new((TuningBox.SelectedItem as TuningPreset)?.Id ?? "standard",
        TunerA4Box.SelectedItem is int hz ? hz : 440, TunerMuteBox.IsChecked == true);
    private DspControls MonitorControls() => TunerMonitorControls(CurrentTone().Controls with { UpAmount=Amount(0),DropAmount=Amount(2),WahAmount=Amount(1),PitchActive = PitchPressed, WahActive = WahPressed, DropActive = DropPressed,LiveResponse=LiveResponseBox.IsChecked==true }, _tunerActive, TunerMuteBox.IsChecked == true);
    internal static DspControls TunerMonitorControls(DspControls controls, bool active, bool silent) => controls with { Muted = controls.Muted || active && silent };
    private void ToggleTuner(object sender, RoutedEventArgs e) => SetTunerActive(!_tunerActive);
    private void SetTunerActive(bool enabled)
    {
        if(enabled) DiagnosticsPanel.Visibility=Visibility.Collapsed;
        _tunerActive = enabled; TunerPanel.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        _engine?.SetTunerEnabled(enabled); UpdateTunerMode(); ClearTuner("Aguardando sinal");
    }
    private void UpdateTunerMode()
    {
        TunerToggleButton.Content = !_tunerActive ? "AFINADOR" : TunerMuteBox.IsChecked == true ? "AFINADOR · MUDO" : "AFINADOR ATIVO";
        TunerToggleButton.Background = new SolidColorBrush(_tunerActive ? Color.FromRgb(44,91,68) : Color.FromRgb(51,57,64));
        if (_loaded) { _engine?.SetControls(MonitorControls()); _dirty = true; }
    }
    private void TuningChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TunerStringBox == null || TuningBox.SelectedItem is not TuningPreset tuning) return;
        TunerStringBox.ItemsSource = new[] {new StringChoice(-1, "Auto · corda mais próxima")}.Concat(tuning.Notes.Select((m,n) =>
            new StringChoice(n, $"{tuning.Notes.Count-n}ª corda · {TuningMath.NoteName(m,tuning.PreferFlats)}"))).ToArray();
        TunerStringBox.SelectedIndex = 0; TunerStringBox.IsEnabled = tuning.Notes.Count != 0;
        TunerStringsText.Text = tuning.Notes.Count == 0 ? "Cromático: qualquer nota dentro da faixa detectada" : "Mais grave → mais aguda:  " +
            string.Join("   ",tuning.Notes.Select((m,n) => $"{tuning.Notes.Count-n}: {TuningMath.NoteName(m,tuning.PreferFlats)}"));
        if (_loaded) { _dirty = true; ClearTuner("Toque uma corda solta"); }
    }
    private void TunerTargetChanged(object sender, SelectionChangedEventArgs e) { if (_loaded) ClearTuner("Toque a corda escolhida"); }
    private void TunerReferenceChanged(object sender, SelectionChangedEventArgs e) { if (_loaded) { _dirty = true; ClearTuner("Referência alterada"); } }
    private void TunerMuteChanged(object sender, RoutedEventArgs e) { if (_loaded) UpdateTunerMode(); }
    private void ClearTuner(string hint)
    {
        _tunerFrequency = 0; _tunerTimestamp = 0;
        TunerNoteText.Text = "—"; TunerFrequencyText.Text = "— Hz"; TunerCentsText.Text = "— cents";
        TunerDirectionText.Text = hint; TunerTargetText.Text = "Toque uma corda por vez"; TunerNeedle.Cents = double.NaN;
        TunerNoteText.Foreground = TunerCentsText.Foreground = new SolidColorBrush(Color.FromRgb(164,172,181));
    }
    private void UpdateTunerReading()
    {
        if (!_tunerActive) return;
        if (_engine == null) { ClearTuner("Inicie o monitor"); return; }
        if (_engine.TunerError is { } error) { ClearTuner("Afinador: " + error); return; }
        var reading = _engine.GetTunerReading();
        if (reading == null || Stopwatch.GetElapsedTime(reading.Timestamp).TotalMilliseconds > 500 || !reading.Pitch.HasPitch) { ClearTuner("Aguardando sinal estável"); return; }
        if (reading.Timestamp == _tunerTimestamp) return;
        _tunerTimestamp = reading.Timestamp; double frequency = reading.Pitch.Frequency;
        if (_tunerFrequency == 0 || Math.Abs(1200 * Math.Log2(frequency/_tunerFrequency)) > 70) _tunerFrequency = frequency;
        else _tunerFrequency += .4 * (frequency-_tunerFrequency);
        DisplayTunerPitch(_tunerFrequency);
    }
    private void DisplayTunerPitch(double frequency)
    {
        var tuning = TuningBox.SelectedItem as TuningPreset ?? TuningCatalog.Get("standard");
        int index = (TunerStringBox.SelectedItem as StringChoice)?.Index ?? -1;
        int a4 = CurrentTunerPreferences().ReferenceA4;
        var target = TuningMath.Target(frequency, tuning, index, a4);
        TunerNoteText.Text = TuningMath.NoteName((int)Math.Round(TuningMath.Midi(frequency,a4)),tuning.PreferFlats);
        TunerFrequencyText.Text = $"{frequency:0.00} Hz"; TunerNeedle.Cents = target.Cents;
        TunerCentsText.Text = $"{target.Cents:+0.0;-0.0;0.0} cents";
        TunerTargetText.Text = (target.StringNumber == 0 ? "Alvo: " : $"{target.StringNumber}ª corda · alvo: ") +
            $"{TuningMath.NoteName(target.Midi,tuning.PreferFlats)} · {target.Frequency:0.00} Hz";
        bool tuned = Math.Abs(target.Cents) <= 3;
        var color = new SolidColorBrush(tuned ? Color.FromRgb(118,208,164) : Color.FromRgb(239,179,91));
        TunerNoteText.Foreground = TunerCentsText.Foreground = color;
        TunerDirectionText.Text = tuned ? "✓ AFINADA" : target.Cents < 0 ? "↑ Aperte a corda" : "↓ Afrouxe a corda";
        if (Math.Abs(Math.Abs(target.Cents)-1200) < 25) TunerDirectionText.Text = "Confira a oitava / harmônico";
    }
    internal void VerifyUiForSmoke()
    {
        if (!_loaded) throw new InvalidOperationException("A biblioteca não foi carregada.");
        if (ModelBox.Items.Count != 46 || IrBox.Items.Count != 42 || _state.Presets.Count(p=>p.Name.StartsWith("PACK ",StringComparison.Ordinal)) != 35 ||
            _state.Presets.Count(p=>p.Name.StartsWith("BAND ",StringComparison.Ordinal))!=16 || _state.Presets.Count(p=>p.Name.StartsWith("HG ",StringComparison.Ordinal))!=10)
            throw new InvalidOperationException("TonePack não apareceu completo nos menus e presets.");
        if (ModelBox.DisplayMemberPath != "DisplayName" || IrBox.DisplayMemberPath != "DisplayName" || PresetBox.DisplayMemberPath != "DisplayName" ||
            ModelBox.Items.Cast<LibraryItem>().Any(p => p.SuggestedUse == ToneUse.Unspecified) ||
            IrBox.Items.Cast<LibraryItem>().Where(p => p.FileName.Length > 0).Any(p => !p.UsageLabel.StartsWith("Sug.: ",StringComparison.Ordinal)) ||
            PresetBox.Items.Cast<PresetOption>().Any(p => p.SuggestedUse == ToneUse.Unspecified))
            throw new InvalidOperationException("Etiquetas de uso ausentes nos menus.");
        var original = CurrentTone();
        if(InputBox.Items.Count==0){InputBox.ItemsSource=new[]{new DeviceChoice("smoke","Entrada simulada",2,48000)};InputBox.SelectedIndex=0;}
        VerifyInputs();
        VerifyAudioOptionsForSmoke();
        if (CurrentAudio()?.SafetyBufferMs != 10) throw new InvalidOperationException("Reserva padrão inesperada.");
        SafetyBufferBox.SelectedIndex = 2; Persist();
        if (_store.Load().LastAudio?.SafetyBufferMs != 20) throw new InvalidOperationException("Reserva do app não foi persistida.");
        SafetyBufferBox.SelectedIndex = 1;
        ModelBox.SelectedIndex = 0; AmpBypass.IsChecked = false; EqEnabledBox.IsChecked = true;
        if (!BrightKnob.IsEnabled || !SagKnob.IsEnabled || !BassKnob.IsEnabled || !AmpVolumeKnob.IsEnabled)
            throw new InvalidOperationException("Controles do Drive básico não foram habilitados.");
        var bassPeer = (IRangeValueProvider)FrameworkElementAutomationPeer.CreatePeerForElement(BassKnob).GetPattern(PatternInterface.RangeValue)!;
        bassPeer.SetValue(4.5);
        if (CurrentTone().Amp?.BassDb != 4.5f) throw new InvalidOperationException("Potenciômetro inacessível por UI Automation.");
        BassKnob.ResetToDefault(); GainSlider.ResetToDefault();
        GainSlider.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(this)!, Environment.TickCount, Key.Up) { RoutedEvent = Keyboard.KeyDownEvent });
        if (GainSlider.Value != .5) throw new InvalidOperationException("Ajuste por teclado falhou.");
        GainSlider.Focus();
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
        GateEnabled.IsChecked = true; GateThreshold.Value = -48; GateRelease.Value = 230;
        var selected = CurrentTone(); LocalStore.ValidateTone(selected);
        PresetName.Text = "UI smoke test"; SavePreset(this, new RoutedEventArgs());
        ChorusEnabled.IsChecked = DelayEnabled.IsChecked = ReverbEnabled.IsChecked = false;
        GateEnabled.IsChecked = false; GateThreshold.Value = -70; GateRelease.Value = 100;
        PresetBox.SelectedItem = PresetBox.Items.Cast<PresetOption>().Single(x => x.Name == "UI smoke test");
        LoadPreset(this, new RoutedEventArgs());
        if (CurrentTone() != selected || _store.Load().Presets.Single(x => x.Name == "UI smoke test").Tone != selected)
            throw new InvalidOperationException("O preset de efeitos não foi preservado pela interface.");
        DeletePreset(this, new RoutedEventArgs());
        if (_state.Presets.Any(p => p.Name == "UI smoke test") || _store.Load().Presets.Any(p => p.Name == "UI smoke test") || CurrentTone() != selected)
            throw new InvalidOperationException("Etiqueta de preset impediu exclusão ou alterou o timbre.");
        ApplyTone(original); Persist();
        VerifyPedalUiForSmoke();
        VerifyWahUiForSmoke();
        VerifyDropUiForSmoke();
        VerifyPresetNavigationForSmoke();
        VerifyPresetFiltersForSmoke();
        VerifyLibraryBrowserForSmoke();
        VerifyRecorderUiForSmoke();
        VerifyTunerUiForSmoke();
        SetTunerActive(false);
        GateEnabled.IsChecked = true; GateThreshold.Value = -55; GateRelease.Value = 150;
        var packExample = _state.Presets.Single(p=>p.Tone.Model?.EndsWith("EXP Brasil Solid Drive.nam",StringComparison.Ordinal)==true);
        BeginPresetChange(PresetBox.Items.Cast<PresetOption>().Single(p=>p.Preset==packExample)).GetAwaiter().GetResult();
        if (!AmpKindText.Text.Contains("EXPERIMENTAL",StringComparison.Ordinal)) throw new InvalidOperationException("Experimento não identificado na interface.");
        PresetBox.SelectedItem = PresetBox.Items.Cast<PresetOption>().Single(p => p.Preset == packExample); PresetName.Text = packExample.Name;
        PitchEnabled.IsChecked = DropEnabled.IsChecked = WahEnabled.IsChecked = FilterEnabled.IsChecked = true;
        DigitalTuningEnabled.IsChecked=true;
        UpdateBoardLayout();
        VerifyCompactLayout();
        StatusText.Text = "Board · AMP → gate → modulações → delay → reverb → CAB final · prévia sem captura real";
    }
    private void VerifyTunerUiForSmoke()
    {
        var originalTone = CurrentTone(); var preferences = CurrentTunerPreferences();
        foreach (bool muted in new[]{false,true}) foreach (bool active in new[]{false,true}) foreach (bool silent in new[]{false,true}) {
            var raw = new DspControls(Muted:muted); var effective = TunerMonitorControls(raw,active,silent);
            if (effective.Muted != (muted || active && silent) || raw.Muted != muted)
                throw new InvalidOperationException("Mute temporário do afinador não preservou o Mudo original.");
        }
        foreach (var tuning in TuningCatalog.All) {
            TuningBox.SelectedItem = tuning;
            if (TunerStringBox.Items.Count != tuning.Notes.Count + 1 || TunerStringBox.IsEnabled != (tuning.Notes.Count > 0))
                throw new InvalidOperationException("Seleção das cordas falhou: " + tuning.Name);
        }
        TuningBox.SelectedItem = TuningCatalog.Get("drop-c"); TunerStringBox.SelectedIndex = 1;
        TunerA4Box.SelectedItem = 442; TunerMuteBox.IsChecked = true; SetTunerActive(true);
        if (!MonitorControls().Muted || CurrentTone().Muted != originalTone.Muted || TunerPanel.Visibility != Visibility.Visible)
            throw new InvalidOperationException("Afinar em silêncio alterou o timbre persistido.");
        double target = TuningMath.Frequency(36,442);
        DisplayTunerPitch(target*Math.Pow(2,12/1200.0));
        if (Math.Abs(TunerNeedle.Cents-12)>1e-6 || !TunerDirectionText.Text.Contains("Afrouxe")) throw new InvalidOperationException("Indicador agudo incorreto.");
        DisplayTunerPitch(target*Math.Pow(2,-12/1200.0));
        if (!TunerDirectionText.Text.Contains("Aperte")) throw new InvalidOperationException("Indicador grave incorreto.");
        DisplayTunerPitch(target);
        if (!TunerDirectionText.Text.Contains("AFINADA") || TunerNoteText.Text!="C2") throw new InvalidOperationException("Indicador de afinação incorreto.");
        DisplayTunerPitch(target*2);
        if (TunerDirectionText.Text.Contains("AFINADA")) throw new InvalidOperationException("Oitava errada foi mostrada como afinada.");
        Persist();
        if (_store.Load().Tuner != new TunerPreferences("drop-c",442,true) || _store.Load().LastTone.Muted!=originalTone.Muted)
            throw new InvalidOperationException("Preferências do afinador não foram preservadas separadamente.");
        SetTunerActive(false);
        if (MonitorControls().Muted!=originalTone.Muted) throw new InvalidOperationException("Mute não foi restaurado ao fechar o afinador.");
        TuningBox.SelectedItem = TuningCatalog.Get(preferences.TuningId); TunerA4Box.SelectedItem = preferences.ReferenceA4;
        TunerMuteBox.IsChecked = preferences.MuteWhileTuning; Persist();
        // Preview is explicitly synthetic and only reachable through --smoke-test.
        TuningBox.SelectedItem = TuningCatalog.Get("drop-c"); TunerStringBox.SelectedIndex = 1; TunerA4Box.SelectedItem = 440;
        SetTunerActive(true);
        var detector = new PitchDetector(12000); double hz = TuningMath.Frequency(36)*Math.Pow(2,1/1200.0);
        var signal = Enumerable.Range(0,PitchDetector.FrameSize).Select(n=>(float)(.2*Math.Sin(2*Math.PI*hz*n/12000))).ToArray();
        var pitch = detector.Analyze(signal); if (!pitch.HasPitch) throw new InvalidOperationException("Sinal de teste não detectado.");
        DisplayTunerPitch(pitch.Frequency);
        StatusText.Text = "Prévia do afinador · C2 sintético de teste, sem captura real";
        TunerHintText.Text = "Exemplo visual com sinal sintético. No uso normal, inicie o monitor e toque uma corda por vez.";
    }
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_canClose) return;
        e.Cancel = true;
        if (_closing) return;
        if(UnsavedLoops && MessageBox.Show(this,"Há pistas do looper não salvas. Sair e descartar essas gravações?","Gravações não salvas",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        _closing = true; _timer.Stop();_inputs.Dispose();
        await _presetChangeTask;
        if (_engine != null) Log("STOP fechamento da janela; " + StatsText.Text);
        await StopMonitor(false);
        await DisposeRecorderAsync();
        if (_loaded) Perform(Persist);
        _canClose = true; _ = Dispatcher.BeginInvoke(new Action(Close));
    }
}
