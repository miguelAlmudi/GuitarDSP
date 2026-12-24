using GuitarDsp.Core.Dsp;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private readonly PedalInputs _inputs=new();
    private readonly float[] _levels=new float[3];
    private readonly bool[] _held=new bool[3];
    private string[] _bindings=["Space","W","D"];
    private bool _axisOnly;
    private int _learning=-1;
    private string? _waitRelease;
    private Button[] LearnButtons=>[PitchLearn,WahLearn,DropLearn];

    private void InitializeInputs()=>_inputs.Init((HwndSource)PresentationSource.FromVisual(this)!,ExternalInput);
    private static IEnumerable<string> Choices(PedalKeySettings keys)=>
        PedalKeySettings.AllowedKeys.Concat([keys.PitchKey,keys.EffectiveWahKey,keys.EffectiveDropKey]).Distinct();
    private static Key ActualKey(KeyEventArgs e)=>e.Key switch{
        Key.System=>e.SystemKey,Key.ImeProcessed=>e.ImeProcessedKey,Key.DeadCharProcessed=>e.DeadCharProcessedKey,_=>e.Key};
    private static string KeyId(Key key)=>PedalKeySettings.AllowedKeys.Contains(key.ToString())?key.ToString():"K"+(int)key;
    private static bool ModifiersAllowed(Key key,ModifierKeys mods)=>key switch{
        Key.RightAlt=> (mods & ~(ModifierKeys.Alt|ModifierKeys.Control))==0,
        Key.LeftAlt=> (mods & ~ModifierKeys.Alt)==0,
        Key.LeftCtrl or Key.RightCtrl=>(mods & ~ModifierKeys.Control)==0,
        Key.LeftShift or Key.RightShift=>(mods & ~ModifierKeys.Shift)==0,
        Key.LWin or Key.RWin=>(mods & ~ModifierKeys.Windows)==0,
        _=>mods==ModifierKeys.None};
    private static string Label(string id)
    {
        if(id.Length==1 || id=="Space")return id;
        if(id[0]=='K' && int.TryParse(id.AsSpan(1),out int code))return (Key)code switch{
            Key.RightAlt=>"AltGr",Key.LeftAlt=>"Alt",Key.Return=>"Enter",_=>((Key)code).ToString()};
        if(id.StartsWith('J'))return id.Replace("-B"," • B").Replace("-A"," • Eixo ").Replace("-P"," • POV ");
        return id;
    }
    private void ShowBindings(params string[] ids)
    {
        _bindings=ids;
        var buttons=LearnButtons;
        for(int i=0;i<3;i++){
            buttons[i].Content=new TextBlock{Text=Label(ids[i]),TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=94};
            buttons[i].ToolTip=Label(ids[i])+" • Clique e pressione uma tecla, botão, direcional, eixo ou MIDI. Botão direito para aprender só eixo ou CC. Clique de novo para cancelar.";
        }
        _inputs.Watch(ids,false);
    }
    private void LearnAxis(object sender,MouseButtonEventArgs e)
    {
        e.Handled=true;
        CancelLearn();
        LearnInput(sender,e);
        _axisOnly=true;
        StatusText.Text="Mova um eixo ou pedal MIDI CC a partir do repouso. Clique para cancelar.";
    }
    private void LearnInput(object sender,RoutedEventArgs e)
    {
        int i=Array.IndexOf(LearnButtons,(Button)sender);
        if(i==_learning){CancelLearn();return;}
        CancelLearn();ResetPitchGesture();ResetDropGesture();ResetWahGesture();
        _waitRelease=null;_axisOnly=false;_learning=i;LearnButtons[i].Content="Ouvindo…";
        StatusText.Text="Pressione uma tecla ou botão, ou mova o pedal / eixo. Clique em Ouvindo… para cancelar.";
        _inputs.Watch(_bindings,true);
    }
    private void CancelLearn()
    {
        if(_learning<0)return;
        _learning=-1;ShowBindings(_bindings);StatusText.Text="Atribuição cancelada.";
    }
    private bool CaptureKey(Key key,KeyEventArgs e)
    {
        if(_learning<0)return false;
        if(!_axisOnly && !e.IsRepeat && key is not (Key.LeftCtrl or Key.None or Key.System))Bind(KeyId(key));
        return true;
    }
    private void Bind(string id)
    {
        int index=_learning;
        if(index<0)return;
        if(_bindings.Where((_,i)=>i!=index).Contains(id)){
            StatusText.Text=Label(id)+" já está em outro pedal. Escolha outro controle.";return;
        }
        var keys=CurrentPedalKeys();
        _learning=-1;
        ApplyPedalKeys(index switch{0=>keys with{PitchKey=id},1=>keys with{WahKey=id},_=>keys with{DropKey=id}});
        Array.Clear(_held);UpdateControls();
        StatusText.Text="Controle atribuído • "+Label(id);
    }
    private float Amount(int i)=>_levels[i]>0?_levels[i]:1;
    private void ExternalInput(string id,float value)
    {
        if(_closing)return;
        if(_waitRelease==id){if(value<=.05f)_waitRelease=null;return;}
        if(_learning>=0){
            if(_axisOnly && !id.Contains("-A") && !id.Contains("-CC"))return;
            if(value>=.32f && IsActive){_waitRelease=id;Bind(id);}
            return;
        }
        ApplyExternal(id,value,IsActive);
    }
    private void ApplyExternal(string id,float value,bool active)
    {
        int i=Array.IndexOf(_bindings,id);
        if(i<0)return;
        bool down=value>.05f,edge=down && !_held[i];_held[i]=down;
        bool toggle=(i==0?PitchToggleBox:i==1?WahToggleBox:DropToggleBox).IsChecked==true;
        bool enabled=(i==0?PitchEnabled:i==1?WahEnabled:DropEnabled).IsChecked==true;
        if(!active || !enabled || _busy || value<0)_levels[i]=0;
        else if(toggle){if(edge)_levels[i]=_levels[i]>0?0:1;}
        else _levels[i]=down?value:0;
        _engine?.SetControls(MonitorControls());
        if(i==0)UpdatePedalLabels();else if(i==1)UpdateWahLabels();else UpdateDropLabels();
    }

    private void VerifyInputs()
    {
        var keys=CurrentPedalKeys();var original=CurrentTone();
        PitchEnabled.IsChecked=WahEnabled.IsChecked=DropEnabled.IsChecked=true;
        void Require(bool ok){if(!ok)throw new InvalidOperationException("Falha na atribuição de pedais.");}
        LearnInput(PitchLearn,new RoutedEventArgs());Bind(KeyId(Key.RightAlt));
        Require(HandlePitchKey(Key.RightAlt,true,false,false,ModifierKeys.Alt|ModifierKeys.Control,true) && PitchPressed);
        Require(HandlePitchKey(Key.RightAlt,false,false,false,0,true) && !PitchPressed);
        LearnInput(WahLearn,new RoutedEventArgs());Bind(KeyId(Key.LeftAlt));
        Require(HandleWahKey(Key.LeftAlt,true,false,false,ModifierKeys.Alt,true) && WahPressed);
        LearnInput(DropLearn,new RoutedEventArgs());Bind(KeyId(Key.Return));
        Require(HandleDropKey(Key.Return,true,false,false,0,true) && DropPressed);
        LearnInput(PitchLearn,new RoutedEventArgs());Bind(KeyId(Key.Return));Require(_learning==0);Bind("J0-B1");
        LearnInput(WahLearn,new RoutedEventArgs());Bind("J0-A3+");
        Require(PedalInputs.DecodeMidi(0,0x400bb0,out var cc,out var level) && cc=="M0-0-CC11");
        LearnInput(DropLearn,new RoutedEventArgs());Bind(cc);
        ApplyExternal("J0-A3+",.45f,true);ApplyExternal(cc,level,true);ApplyExternal("J0-B1",1,true);
        Require(PitchPressed && WahPressed && DropPressed && MonitorControls().WahAmount==.45f && MonitorControls().DropAmount==level);
        Persist();Require(_store.Load().PedalKeys==CurrentPedalKeys());
        ApplyExternal("J0-A3+",-1,true);Require(!WahPressed);
        PitchWindowDeactivated(this,EventArgs.Empty);Require(!DropPressed && !PitchPressed);
        ApplyPedalKeys(keys);ApplyTone(original);Persist();
    }
}
