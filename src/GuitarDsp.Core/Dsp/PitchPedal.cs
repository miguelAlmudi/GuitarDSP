using NAudio.Dsp;

namespace GuitarDsp.Core.Dsp;

/// <summary>Original streaming phase vocoder: 2048/256 by default, 4096/512 for continuous tuning.
/// Legacy reference retained for comparison/tests. Live monitoring uses PitchRack.
/// Creative pitch bend without formant preservation or proprietary pedal algorithms.</summary>
public sealed class PitchPedal
{
    public const int WindowSize=2048, HopSize=256;
    private readonly int _rate;
    private readonly int _size, _hopSize, _fftPower;
    public int AnalysisSize=>_size;
    private readonly float[] _input,_overlap,_window;
    private readonly float[] _lastPhase,_phase;
    private readonly float[] _magnitude,_frequency;
    private readonly Complex[] _fft;
    private int _write,_read,_hop,_remaining;
    private float _semitones,_target,_step,_wet;
    private bool _running;
    public float CurrentSemitones=>_semitones;
    public bool WetActive=>_wet>.0001f;
    public PitchPedal(int sampleRate, int analysisSize=WindowSize)
    {
        if(sampleRate is < 8000 or > 192000)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        _rate=sampleRate;
        if(analysisSize is not (2048 or 4096))throw new ArgumentOutOfRangeException(nameof(analysisSize));
        _size=analysisSize;_hopSize=_size/8;_fftPower=_size==2048?11:12;
        _input=new float[_size];_overlap=new float[_size*2];_window=new float[_size];
        _lastPhase=new float[_size/2+1];_phase=new float[_size/2+1];_magnitude=new float[_size/2+1];_frequency=new float[_size/2+1];_fft=new Complex[_size];

        for(int n=0;n<_size;n++)_window[n]=(float)(.5-.5*Math.Cos(2*Math.PI*n/_size));
    }
    public void Process(float[] input,float[] output,int count,PitchSettings settings,bool pressed)
        =>Process(input,output,count,settings.Enabled,settings.Semitones,settings.RiseMs,settings.FallMs,settings.Mix,pressed);
    internal void Process(float[] input,float[] output,int count,bool enabled,float semitones,float riseMs,float fallMs,float mix,bool pressed)
    {
        float target=enabled && pressed?semitones:0;
        if(target!=_target){
            _target=target;_remaining=Math.Max(1,(int)Math.Round((target==0?fallMs:riseMs)*_rate/1000));
            _step=(_target-_semitones)/_remaining;
        }
        bool run=enabled || _wet>0 || _remaining>0;
        if(run && !_running){Array.Clear(_overlap);Array.Clear(_lastPhase);Array.Clear(_phase);_hop=0;}
        _running=run;
        for(int n=0;n<count;n++){
            if(_remaining>0){_semitones+=_step;if(--_remaining==0)_semitones=_target;}
            float dry=input[n];_input[_write]=dry;if(++_write==_size)_write=0;
            if(run && ++_hop==_hopSize){_hop=0;Transform(Math.Pow(2,_semitones/12.0));}
            float shifted=_overlap[_read];_overlap[_read]=0;
            if(++_read==_overlap.Length)_read=0;
            float wetTarget=Math.Abs(_semitones)<.001f?0:mix;
            _wet=Move(_wet,wetTarget,1f/(.012f*_rate));
            output[n]=_wet==0?dry:dry+_wet*(shifted-dry);
        }
    }
    private void Transform(double ratio)
    {
        for(int k=0;k<_size;k++){_fft[k].X=_input[(_write+k)%_size]*_window[k];_fft[k].Y=0;}
        FastFourierTransform.FFT(true,_fftPower,_fft);
        Array.Clear(_magnitude);Array.Clear(_frequency);
        double binAngle=2*Math.PI/_size;
        for(int k=0;k<=_size/2;k++){
            float phase=MathF.Atan2(_fft[k].Y,_fft[k].X);
            double error=phase-_lastPhase[k]-binAngle*k*_hopSize;
            error-=2*Math.PI*Math.Round(error/(2*Math.PI));_lastPhase[k]=phase;
            double frequency=k+error/(binAngle*_hopSize);
            int destination=(int)Math.Round(k*ratio);
            if(destination<0 || destination>_size/2)continue;
            float magnitude=MathF.Sqrt(_fft[k].X*_fft[k].X+_fft[k].Y*_fft[k].Y);
            _magnitude[destination]+=magnitude;
            _frequency[destination]+=magnitude*(float)(frequency*ratio);
        }
        Array.Clear(_fft);
        for(int k=0;k<=_size/2;k++){
            double frequency=_magnitude[k]>1e-12f?_frequency[k]/_magnitude[k]:k;
            _phase[k]=(float)Math.IEEERemainder(_phase[k]+frequency*binAngle*_hopSize,2*Math.PI);
            _fft[k].X=_magnitude[k]*MathF.Cos(_phase[k]);_fft[k].Y=_magnitude[k]*MathF.Sin(_phase[k]);
            if(k>0 && k<_size/2){_fft[_size-k].X=_fft[k].X;_fft[_size-k].Y=-_fft[k].Y;}
        }
        _fft[0].Y=_fft[_size/2].Y=0;
        FastFourierTransform.FFT(false,_fftPower,_fft);
        // Eight overlapping Hann windows: sum of squares = 3. NAudio forward scales by 1/N.
        for(int k=0;k<_size;k++)_overlap[(_read+k)%_overlap.Length]+=_fft[k].X*_window[k]/3;
    }
    internal static float Move(float from,float to,float step)=>from<to?Math.Min(to,from+step):Math.Max(to,from-step);
}
