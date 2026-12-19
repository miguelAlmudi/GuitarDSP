using System.Windows;
using System.Windows.Controls;
using GuitarDsp.Core.Audio;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private DeviceChoice? MatchingOutput()=>InputBox.SelectedItem is DeviceChoice input
        ?DeviceRouting.MatchingOutput(input,OutputBox.Items.Cast<DeviceChoice>().ToArray()):null;
    private void OutputChanged(object sender,SelectionChangedEventArgs e)=>UpdateDeviceHints();
    private void UpdateDeviceHints()
    {
        if(DevicePeriodHint==null || SameInterfaceButton==null || OutputBox==null)return;
        var input=InputBox.SelectedItem as DeviceChoice;var output=OutputBox.SelectedItem as DeviceChoice;
        var paired=MatchingOutput();SameInterfaceButton.IsEnabled=paired!=null && paired.Id!=output?.Id;
        SameInterfaceButton.ToolTip=paired==null?"Não há uma saída correspondente única. Escolha manualmente.":"Selecionar no GuitarDSP: "+paired.Name;
        DevicePeriodHint.Text=(input==null?"Selecione a entrada":"Entrada: "+DeviceRouting.PeriodDescription(input))+" · "+
            (output==null?"selecione a saída":"Saída: "+DeviceRouting.PeriodDescription(output))+". O período efetivo aparece ao iniciar.";
    }
    private void UseSameInterface(object sender,RoutedEventArgs e)
    {
        if(_busy || _engine!=null)return;
        if(MatchingOutput() is {} output){OutputBox.SelectedItem=output;_dirty=true;UpdateDeviceHints();}
    }
    private void LiveResponseChanged(object sender,RoutedEventArgs e)
    {
        if(!_loaded)return;
        UpdateLabels();_dirty=true;
    }
    private void VerifyAudioOptionsForSmoke()
    {
        var tone=CurrentTone();var output=OutputBox.SelectedItem;bool live=LiveResponseBox.IsChecked==true;
        var response=CurrentDigitalTuning().Response;
        LiveResponseBox.IsChecked=true;Persist();
        if(CurrentTone()!=tone || !MonitorControls().LiveResponse || _store.Load().LastAudio?.LiveResponse!=true || DigitalResponseBox.IsEnabled ||
            CurrentDigitalTuning().Response!=response || !DigitalTuningHint.Text.Contains("AO VIVO") || !PitchDelayText.Text.Contains("16"))
            throw new InvalidOperationException("Resposta ao vivo alterou o preset ou não chegou aos controles/mostradores.");
        if(!IsPitchEditor(LiveResponseBox) || !IsPresetEditor(LiveResponseBox))throw new InvalidOperationException("Atalhos capturariam o controle de áudio.");
        if(MatchingOutput() is {} match){UseSameInterface(this,new RoutedEventArgs());if((OutputBox.SelectedItem as DeviceChoice)!=match)throw new InvalidOperationException("Pareamento de interface não foi aplicado.");}
        if(string.IsNullOrWhiteSpace(DevicePeriodHint.Text))throw new InvalidOperationException("Períodos do driver ausentes.");
        SetBusy(true);if(LiveResponseBox.IsEnabled || SameInterfaceButton.IsEnabled)throw new InvalidOperationException("Opções de sessão não foram bloqueadas.");
        SetBusy(false);OutputBox.SelectedItem=output;LiveResponseBox.IsChecked=live;Persist();
        if(CurrentTone()!=tone || CurrentDigitalTuning().Response!=response || !DigitalResponseBox.IsEnabled)throw new InvalidOperationException("Preferência do preset não foi restaurada.");
    }
}
