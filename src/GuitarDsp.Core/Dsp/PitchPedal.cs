using NAudio.Dsp;

namespace GuitarDsp.Core.Dsp;

/// <summary>Original streaming phase vocoder: 2048-sample window, 256-sample hop.
/// Creative pitch bend without formant preservation or proprietary pedal algorithms.</summary>
public sealed class PitchPedal
{
    public const int WindowSize=2048, HopSize=256;
    private readonly int _rate;
    private readonly float[] _input=new float[WindowSize],_overlap=new float[WindowSize*2],_window=new float[WindowSize];
    private readonly float[] _lastPhase=new float[WindowSize/2+1],_phase=new float[WindowSize/2+1];
    private readonly float[] _magnitude=new float[WindowSize/2+1],_frequency=new float[WindowSize/2+1];
    private readonly Complex[] _fft=new Complex[WindowSize];
    private int _write,_read,_hop,_remaining;
    private float _semitones,_target,_step,_wet;
    private bool _running;
    public float CurrentSemitones=>_semitones;
    public PitchPedal(int sampleRate)
    {
        if(sampleRate is < 8000 or > 192000)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        _rate=sampleRate;
        for(int n=0;n<WindowSize;n++)_window[n]=(float)(.5-.5*Math.Cos(2*Math.PI*n/WindowSize));
    }
    public void Process(float[] input,float[] output,int count,PitchSettings settings,bool pressed)
    {
        float target=settings.Enabled && pressed?settings.Semitones:0;
        if(target!=_target){
            _target=target;_remaining=Math.Max(1,(int)Math.Round((target==0?settings.FallMs:settings.RiseMs)*_rate/1000));
            _step=(_target-_semitones)/_remaining;
        }
        bool run=settings.Enabled || _wet>0 || _remaining>0;
        if(run && !_running){Array.Clear(_overlap);Array.Clear(_lastPhase);Array.Clear(_phase);_hop=0;}
        _running=run;
        for(int n=0;n<count;n++){
            if(_remaining>0){_semitones+=_step;if(--_remaining==0)_semitones=_target;}
            float dry=input[n];_input[_write]=dry;if(++_write==WindowSize)_write=0;
            if(run && ++_hop==HopSize){_hop=0;Transform(Math.Pow(2,_semitones/12.0));}
            float shifted=_overlap[_read];_overlap[_read]=0;
            if(++_read==_overlap.Length)_read=0;
            float wetTarget=Math.Abs(_semitones)<.001f?0:settings.Mix;
            _wet=Move(_wet,wetTarget,1f/(.012f*_rate));
            output[n]=_wet==0?dry:dry+_wet*(shifted-dry);
        }
    }
    private void Transform(double ratio)
    {
        for(int k=0;k<WindowSize;k++){_fft[k].X=_input[(_write+k)%WindowSize]*_window[k];_fft[k].Y=0;}
        FastFourierTransform.FFT(true,11,_fft);
        Array.Clear(_magnitude);Array.Clear(_frequency);
        const double binAngle=2*Math.PI/WindowSize;
        for(int k=0;k<=WindowSize/2;k++){
            float phase=MathF.Atan2(_fft[k].Y,_fft[k].X);
            double error=phase-_lastPhase[k]-binAngle*k*HopSize;
            error-=2*Math.PI*Math.Round(error/(2*Math.PI));_lastPhase[k]=phase;
            double frequency=k+error/(binAngle*HopSize);
            int destination=(int)Math.Round(k*ratio);
            if(destination>WindowSize/2)continue;
            float magnitude=MathF.Sqrt(_fft[k].X*_fft[k].X+_fft[k].Y*_fft[k].Y);
            _magnitude[destination]+=magnitude;
            _frequency[destination]+=magnitude*(float)(frequency*ratio);
        }
        Array.Clear(_fft);
        for(int k=0;k<=WindowSize/2;k++){
            double frequency=_magnitude[k]>1e-12f?_frequency[k]/_magnitude[k]:k;
            _phase[k]=(float)Math.IEEERemainder(_phase[k]+frequency*binAngle*HopSize,2*Math.PI);
            _fft[k].X=_magnitude[k]*MathF.Cos(_phase[k]);_fft[k].Y=_magnitude[k]*MathF.Sin(_phase[k]);
            if(k>0 && k<WindowSize/2){_fft[WindowSize-k].X=_fft[k].X;_fft[WindowSize-k].Y=-_fft[k].Y;}
        }
        _fft[0].Y=_fft[WindowSize/2].Y=0;
        FastFourierTransform.FFT(false,11,_fft);
        // Eight overlapping Hann windows: sum of squares = 3. NAudio forward scales by 1/N.
        for(int k=0;k<WindowSize;k++)_overlap[(_read+k)%_overlap.Length]+=_fft[k].X*_window[k]/3;
    }
    internal static float Move(float from,float to,float step)=>from<to?Math.Min(to,from+step):Math.Max(to,from-step);
}
