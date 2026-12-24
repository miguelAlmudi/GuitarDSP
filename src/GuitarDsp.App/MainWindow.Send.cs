using GuitarDsp.Core.Audio;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private void ShowCableGuide(object sender,System.Windows.RoutedEventArgs e)
    {
        const string guide="1. Instale o VB-CABLE oficial como administrador e reinicie o Windows. Mantenha seus fones como saída padrão.\n\n2. Com o monitor parado, clique em Atualizar. Escolha a guitarra USB na entrada, os fones na saída principal e CABLE Input na 2ª saída. Marque WET e inicie o monitor.\n\n3. No BandLab, escolha CABLE Output na pista Voice/Audio, canais 1 + 2 e monitoramento desligado. O envio contém somente a guitarra com efeitos, sem os loops.\n\nAbrir o site oficial do VB-CABLE?";
        if(System.Windows.MessageBox.Show(this,guide,"Gravar com efeitos",System.Windows.MessageBoxButton.YesNo)==System.Windows.MessageBoxResult.Yes)
            Perform(()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://vb-audio.com/Cable/"){UseShellExecute=true}));
    }
    private WetOutput? _wetOutput;
    private void ReloadSend()
    {
        string? id=(SendBox.SelectedItem as DeviceChoice)?.Id ?? _state.WetDeviceId;
        var outputs=OutputBox.Items.Cast<DeviceChoice>().ToArray();
        SendBox.ItemsSource=outputs;
        SendBox.SelectedItem=id==null?outputs.FirstOrDefault(x=>x.Name.Contains("CABLE Input",StringComparison.OrdinalIgnoreCase)):outputs.FirstOrDefault(x=>x.Id==id);
        if(!_loaded)SendEnabled.IsChecked=id!=null;
        SendStatus.Text=id!=null && SendBox.SelectedItem==null?"Saída salva indisponível. Selecione outro destino.":SendBox.SelectedItem==null?"Para usar com o BandLab, instale o VB-CABLE e clique em Atualizar.":"BandLab • entrada CABLE Output · monitor da pista desligado";
    }

    private void StartSend(AudioSettings settings,EngineReport report)
    {
        SendStatus.Text="Envio desligado";
        if(SendEnabled.IsChecked!=true)return;
        if(SendBox.SelectedItem is not DeviceChoice output || output.Id==settings.OutputId){
            SendStatus.Text="Envio inativo • escolha uma segunda saída diferente dos fones.";
            return;
        }
        var input=InputBox.SelectedItem as DeviceChoice;
        if(input?.Name.Contains("CABLE Output",StringComparison.OrdinalIgnoreCase)==true && output.Name.Contains("CABLE Input",StringComparison.OrdinalIgnoreCase)){
            SendStatus.Text="Envio bloqueado • selecione a guitarra na entrada para evitar retorno.";
            return;
        }
        try{
            _wetOutput=new WetOutput(output.Id,report.OutputSampleRate);
            _engine!.SetSend(_wetOutput.Send);
            RefreshSend();
        }catch(Exception ex){SendStatus.Text="Envio indisponível • "+ex.Message;}
    }
    private void RefreshSend()
    {
        if(_wetOutput is not {} output)return;
        if(output.Error is {} error){_engine?.SetSend(null);SendStatus.Text="Envio interrompido • "+error;return;}
        var send=output.Send;
        SendStatus.Text=$"WET • {send.WaveFormat.SampleRate} Hz · {send.Delivered} frames · faltas {send.Rebuffers} · descartes {send.Dropped}";
    }
    private async Task StopSend()
    {
        if(_wetOutput is not {} output)return;
        _wetOutput=null;
        try{await output.DisposeAsync();SendStatus.Text="Envio parado";}
        catch(Exception ex){SendStatus.Text=ex.Message;}
    }
}
