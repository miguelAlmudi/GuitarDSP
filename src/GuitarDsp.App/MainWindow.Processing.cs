using System.Windows.Media;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private EngineReport? _monitorReport;
    private void UpdateProcessingDisplay(EngineStats? stats=null)
    {
        var tone=CurrentTone();var report=_monitorReport;
        int enabled=stats?.ActiveEffects ?? DspActivity.CountEnabled(tone.Controls,tone.Ir!=null);
        ActiveEffectsText.Text=$"EFEITOS LIGADOS: {enabled} / {DspActivity.ModuleCount}";
        ActiveEffectsText.ToolTip="Conta módulos ligados, incluindo AMP/CAB e pedais armados. Um pedal armado conta mesmo sem tecla pressionada. EQ pertence ao AMP. Quantidade não determina o custo de processamento.";
        double budget=1000.0*DspChain.BlockSize/(report?.SampleRate ?? 48000);
        double load=stats==null?0:stats.RecentDspMs/budget*100;
        DspBudgetMeter.Value=load;
        DspBudgetMeter.Foreground=load>=85?Brushes.OrangeRed:load>=65?Brushes.Goldenrod:Brushes.MediumAquamarine;
        DspBudgetText.Text=stats==null?"DSP: inicie o monitor para medir":"DSP: "+$"{stats.RecentDspMs:0.00} / {budget:0.00} ms por bloco · {load:0}% · pico {stats.WorstDspMs:0.00} ms"+(load>=85?" · POUCA MARGEM":"");
        DspBudgetText.ToolTip="Tempo recente medido da cadeia DSP por bloco de 128 amostras (média suavizada de 0,5 s). Não inclui driver, conversão de taxa ou CPU total. Não deve ser somado às filas como atraso fixo. Pico da sessão: "+$"{stats?.WorstDspMs ?? 0:0.00} ms.";
        if(stats!=null && report!=null) {
            double windowMs=1000.0*stats.PitchWindowSamples/report.SampleRate;
            PitchDelayText.Text=$"Pitch: buffering do algoritmo: {windowMs:0.0} ms (referência)";
            PitchDelayText.ToolTip="Up, Drop e afinação compartilham análise e síntese: os atrasos não se somam por pedal. Mix parcial pode gerar até quatro vozes alinhadas. Inclui o bloco de automação de 16 amostras. É referência de buffering do software, não latência física medida.";
            QueueDelayText.Text=$"Filas agora: entrada {1000.0*stats.QueuedFrames/report.InputSampleRate:0.0} ms + wet pronto {1000.0*stats.WetQueuedFrames/report.OutputSampleRate:0.0} ms + saída {1000.0*stats.OutputPaddingFrames/report.OutputSampleRate:0.0} ms · latência total não medida.";
            if(stats.RenderStarvations>0)QueueDelayText.Text+=$" · ALERTA: saída esvaziou {stats.RenderStarvations} vez(es). Reduza os efeitos ou revise período/reserva.";
        } else {
            var response=CurrentDigitalTuning().Response;
            PitchDelayText.Text=LiveResponseBox.IsChecked==true
                ?$"Pitch ao vivo: Up/Drop/Afinação {1000.0*PitchRack.ReportedBufferingSamples(48000,true,liveResponse:true)/48000:0.0} ms a 48 kHz · EXP (referência)"
                :"Buffer pitch a 48 kHz: Up/Drop 27,0 ms · Afinação "+(response==DigitalTuningResponse.Fast?"rápida 27,0":"qualidade 48,3")+" ms (referência)";
            QueueDelayText.Text="Filas e processamento aparecem ao iniciar. AMP/CAB mantêm histórico mesmo em bypass; reverberação e ecos têm seus próprios tempos.";
        }
    }
}
