namespace WirePulse;
public readonly record struct BeatFrame(double Pulse,double Bpm,double Confidence,long Count);

/// Spectral-flux onset detector plus autocorrelation tempo estimate. No song metadata or fake beat clock.
public sealed class BeatTracker {
 readonly BassPeriod bassPeriod=new();
 readonly double[] previous=new double[64],history=new double[480],intervals=new double[12];int cursor,samples,intervalCount,intervalCursor,estimateAt;double time,lastBeat=-100,mean=.001,pulse,bpm,confidence,quiet,previousEnergy;long beats;
 public BeatFrame Feed(ReadOnlySpan<double> bands,ReadOnlySpan<double> high,double energy,double dt,bool estimate=true,bool bassOnly=false,double bassLevel=0){time+=dt;pulse*=Math.Exp(-dt*7);double novelty=0,weight=0;for(int i=0;i<64;i++){double w=bassOnly&&high[i]>160?0:high[i]<=250?2:1;novelty+=Math.Max(0,bands[i]-previous[i])*w;weight+=w;previous[i]=bands[i];}novelty/=Math.Max(1,weight);novelty=Math.Max(novelty,Math.Max(0,energy-previousEnergy)*.25);previousEnergy=energy;
  if(energy<.0001){quiet+=dt;novelty=0;}else quiet=0;
  double threshold=Math.Max(.002,mean*1.8);if(quiet==0&&novelty>threshold&&time-lastBeat>.18){double interval=time-lastBeat;if(estimate&&interval is >.23 and <1.6){intervals[intervalCursor++%intervals.Length]=interval;intervalCount=Math.Min(intervalCount+1,intervals.Length);}lastBeat=time;beats++;pulse=Math.Clamp(novelty/Math.Max(.008,threshold*2),.3,1);}
  mean+=Math.Min(1,dt/1.5)*(novelty-mean);if(estimate){history[cursor]=novelty;cursor=(cursor+1)%history.Length;samples=Math.Min(history.Length,samples+1);if(++estimateAt>=30){estimateAt=0;Estimate(dt);}}
  if(!estimate || quiet>2){
   cursor=samples=intervalCount=intervalCursor=estimateAt=0;
   bpm=confidence=0;
  }
  if(quiet>2)pulse=0;
  var classic=new BeatFrame(pulse,bpm,confidence,beats);
  return OperatingSystem.IsWindows()?bassPeriod.Apply(classic,bassLevel,novelty,dt,estimate && quiet<.4):classic;
 }
 void Estimate(double dt){if(samples<180||intervalCount<2)return;Span<double> sorted=stackalloc double[intervalCount];intervals.AsSpan(0,intervalCount).CopyTo(sorted);sorted.Sort();double prior=60/sorted[sorted.Length/2];while(prior<40)prior*=2;while(prior>240)prior/=2;
  double best=0;int bestLag=0;int minLag=Math.Max(2,(int)Math.Floor(60/(240*dt))),maxLag=Math.Min(samples/2,(int)Math.Ceiling(60/(40*dt)));
  for(int lag=minLag;lag<=maxLag;lag++){double dot=0,a=0,b=0;for(int i=lag;i<samples;i++){double x=history[(cursor-1-i+history.Length*2)%history.Length],y=history[(cursor-1-i+lag+history.Length*2)%history.Length];dot+=x*y;a+=x*x;b+=y*y;}double correlation=dot/Math.Sqrt(Math.Max(1e-12,a*b));double candidate=60/(lag*dt);double score=correlation+.6*Math.Exp(-Math.Pow(Math.Log(candidate/prior)/.15,2));if(score>best){best=score;bestLag=lag;confidence=correlation;}}
  if(bestLag>0&&confidence>.18){double candidate=60/(bestLag*dt);bpm=bpm==0||Math.Abs(bpm-candidate)>15?candidate:bpm*.7+candidate*.3;}
 }
}

internal sealed class TempoGrid
{
    long count;
    double period, phase, pulse, sinceHit;
    public void Reset(long beats) { count=beats; period=phase=pulse=sinceHit=0; }

    public double Step(BeatFrame beat,double dt,double bpm,bool audible,double? anchor=null)
    {
        bool hit=beat.Count>count;
        count=beat.Count;
        if(!audible){
            // Carry phase over a short rest without emitting visual or audible ticks.
            if(period>0 && bpm>0 && (sinceHit+=dt)<=period*5){
                phase=(phase+dt/period)%1;pulse=0;
            }else Reset(count);
            return 0;
        }
        if(!(bpm>=20 && bpm<=400)){Reset(count);return beat.Pulse;}
        double next=60/bpm;
        if(Math.Abs(period-next)>next*.10) Reset(count);
        if(period==0){
            if(!hit)return 0;
            period=next;
            return pulse=1;
        }
        period+=(next-period)*.1;
        phase+=dt/period;
        if(anchor is double target){
            double offset=target-phase;
            phase+=.35*(offset-Math.Round(offset));
        }
        sinceHit+=dt;
        pulse*=Math.Exp(-dt*9);
        if(hit){
            sinceHit=0;
            double error=phase-Math.Round(phase);
            if(Math.Abs(error)<.22)phase-=error*.22;
        }
        if(sinceHit>Math.Max(1,period*3)){Reset(count);return 0;}
        if(phase>=1-1e-9){phase-=1;pulse=1;}
        return pulse;
    }
}

// Estimate tempo separately from the classic visual onset envelope.
internal sealed class BassPeriod
{
    const int Size=360;
    readonly double[] bass=new double[Size], wide=new double[Size], scores=new double[182];
    int head,length,ticks;
    double previous,tempo,confidence;

    public BeatFrame Apply(BeatFrame classic,double level,double flux,double dt,bool enabled)
    {
        if(!enabled || level<0 || !double.IsFinite(level)){
            head=length=ticks=0;previous=tempo=confidence=0;return classic;
        }
        double envelope=Math.Log(1+100*level);
        bass[head]=Math.Max(0,envelope-previous);
        wide[head]=flux;
        previous=envelope;head=(head+1)%Size;length=Math.Min(Size,length+1);
        if(++ticks>=24){ticks=0;Estimate(dt);}
        return confidence>=.45 ? classic with {Bpm=tempo,Confidence=confidence} : classic;
    }

    void Estimate(double dt)
    {
        confidence=0;
        if(length<144 || dt<=0)return;
        int first=Math.Max(2,(int)Math.Floor(60/(240*dt)));
        int last=Math.Min(90,Math.Min(length/2,(int)Math.Ceiling(60/(40*dt))));
        if(first>last)return;
        // Score low-frequency attacks, using full-band timing as support.
        int limit=Math.Min(last*2,length*2/3);
        for(int lag=first-1;lag<=limit+1;lag++){
            double dot=0,a=0,b=0,cross=0,x=0,y=0;
            for(int i=lag;i<length;i++){
                int j=(head-i-1+Size)%Size,k=(j+lag)%Size;
                dot+=bass[j]*bass[k];a+=bass[j]*bass[j];b+=bass[k]*bass[k];
                cross+=wide[j]*wide[k];x+=wide[j]*wide[j];y+=wide[k]*wide[k];
            }
            scores[lag]=.8*dot/Math.Sqrt(Math.Max(1e-8,a*b))+.2*cross/Math.Sqrt(Math.Max(1e-12,x*y));
        }
        double best=0;int peak=0;
        for(int lag=first;lag<=last;lag++){
            double value=scores[lag];
            if(value<.45 || value<scores[lag-1] || value<scores[lag+1])continue;
            double support=lag*2<=limit?scores[lag*2]:value;
            double score=.78*value+.22*support;
            if(tempo>0 && Math.Abs(60/(dt*lag)-tempo)<4)score+=.035;
            if(score>best*1.14){best=score;peak=lag;}
        }
        if(peak==0)return;
        double l=scores[peak-1],r=scores[peak+1],center=scores[peak];
        double offset=Math.Clamp(.5*(r-l)/Math.Max(1e-8,2*center-l-r),-.5,.5);
        double candidate=Math.Clamp(60/(dt*(peak+offset)),40,240);
        tempo=Math.Abs(tempo-candidate)<5?.65*tempo+.35*candidate:candidate;
        confidence=Math.Min(1,center);
    }
}
