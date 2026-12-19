namespace WirePulse;

// Three onset envelopes at the analyzer hop rate. No PCM or metadata is retained here.
internal sealed class Centurion
{
    const int Capacity=720, MaxLag=293;
    readonly double[,] history=new double[3,Capacity];
    readonly double[] smooth=new double[Capacity];
    readonly double[] previous=new double[64], scores=new double[211], votes=new double[211], corr=new double[MaxLag+1];
    int count, cursor, countdown, agreement, candidate;
    double quiet,octaveEvidence;
    internal double Bpm {get; private set;}
    internal double Confidence {get; private set;}
    internal bool Locked {get; private set;}

    internal void Reset()
    {
        count=cursor=countdown=agreement=candidate=0;
        Bpm=Confidence=quiet=octaveEvidence=0;
        Locked=false;frames=pathLength=0;Phase=null;
        Array.Clear(previous);
        Array.Clear(votes);
    }

    internal void Feed(double[] bands,double[] upper,double dt,bool identified)
    {

        double bass=0,mid=0,high=0,peak=0;
        for(int i=1;i<64;i++){
            double hz=upper[i];
            if(hz<30 || hz>=12500)continue;
            double rise=Math.Max(0,bands[i]-previous[i]);
            peak=Math.Max(peak,bands[i]);
            previous[i]=bands[i];
            if(hz<=165)bass+=rise;
            else if(hz<=1800)mid+=rise;
            else high+=rise;
        }
        quiet=peak<.01?quiet+dt:0;
        if(!Locked && quiet>2){Reset();return;}
        Push(bass,mid,high,dt,identified);
    }

    internal void Push(double bass,double mid,double high,double dt,bool identified)
    {
        frames++;Phase=null;
        history[0,cursor]=Math.Sqrt(bass);
        history[1,cursor]=Math.Sqrt(mid);
        history[2,cursor]=Math.Sqrt(high);
        cursor=(cursor+1)%Capacity;
        count=Math.Min(Capacity,count+1);
        if(count<360 || --countdown>0)return;
        countdown=120;
        Trace(dt);
        if(Locked)return;
        Array.Clear(subdivisions);
        Array.Clear(scores);
        for(int band=0;band<3;band++)Accumulate(band,dt);
        int best=60;
        for(int b=60;b<=210;b++){
            votes[b]=votes[b]*(identified?.91:.58)+scores[b];
            if(votes[b]>votes[best])best=b;
        }
        double strength=scores[best];
        // Strong bass accents can occur every other beat. Require repeated
        // subdivisions in the treble before choosing the double-time reading.
        if(best<=105){
            double evidence=subdivisions[best];
            octaveEvidence=octaveEvidence==0?evidence:.7*octaveEvidence+.3*evidence;
            if(scores[2*best]>.075 && octaveEvidence>.36){
                best*=2;
                // The double-time peak need not be an even integer.
                int center=best;
                for(int b=center-1;b<=Math.Min(210,center+1);b++)
                    if(votes[b]>votes[best])best=b;
            }
        }else octaveEvidence=0;
        if(strength<.12){agreement=0;return;}
        agreement=Math.Abs(best-candidate)<=1?agreement+1:1;
        candidate=best;
        Confidence=Math.Min(.96,.25+strength*.8+Math.Min(agreement,6)*.05);
        if(Bpm==0 || agreement>=2)Bpm=best;
        Locked=identified && ((agreement>=7 && strength>.25) || (agreement>=10 && strength>.17));
    }

    // Rolling Ellis-style beat path. Times are seconds from the first analyzed hop.
    readonly double[] onset=new double[Capacity], pathScore=new double[Capacity], times=new double[Capacity];
    readonly int[] predecessor=new int[Capacity];
    long frames;
    int pathLength;
    internal ReadOnlySpan<double> BeatTimes=>times.AsSpan(0,pathLength);
    internal double? Phase {get; private set;}

    void Trace(double dt)
    {
        Phase=null;pathLength=0;
        if(Bpm<=0 || Confidence<.45)return;
        double period=60/(Bpm*dt),sigma=period/32,peak=0,total=0;
        int n=Math.Min(count,360),start=(cursor+Capacity-n)%Capacity;
        double Flux(int i){
            int k=(start+i)%Capacity;
            return .58*history[0,k]+.29*history[1,k]+.13*history[2,k];
        }
        for(int i=0;i<n;i++){
            double value=Flux(i);
            total+=value;
            if(i>=30)total-=Flux(i-30);
            onset[i]=Math.Max(0,value-total/Math.Min(i+1,30));
            peak=Math.Max(peak,onset[i]);
        }
        if(peak<.01)return;
        int radius=(int)Math.Ceiling(3*sigma),lo=(int)Math.Round(period/2),hi=(int)Math.Round(period*2);
        int tail=n-hi;
        for(int i=0;i<n;i++){
            double local=0,norm=0,best=0;
            for(int j=Math.Max(0,i-radius);j<=Math.Min(n-1,i+radius);j++){
                double w=Math.Exp(-.5*(i-j)*(i-j)/(sigma*sigma));
                local+=w*onset[j];norm+=w;
            }
            predecessor[i]=-1;
            for(int j=Math.Max(0,i-hi);j<=i-lo;j++){
                double error=Math.Log((i-j)/period);
                double score=pathScore[j]-100*error*error;
                if(score>best){best=score;predecessor[i]=j;}
            }
            pathScore[i]=best+local/(norm*peak);
            if(i>=n-hi && pathScore[i]>pathScore[tail])tail=i;
        }
        for(int i=tail;i>=0;i=predecessor[i])times[pathLength++]=(frames-n+i)*dt;
        Array.Reverse(times,0,pathLength);
        if(pathLength>=4 && pathScore[tail]>1)
            Phase=((n-1-tail)/period)%1;
    }
    readonly double[] subdivisions=new double[106];
    void Accumulate(int band,double dt)
    {
        double sum=0,energy=0;
        int start=(cursor+Capacity-count)%Capacity;
        for(int i=0;i<count;i++){
            double raw=history[band,(start+i)%Capacity];
            sum+=raw;
            if(i>=30)sum-=history[band,(start+i-30)%Capacity];
            double value=Math.Max(0,raw-sum/Math.Min(i+1,30));
            smooth[i]=value;energy+=value*value;
        }
        if(energy<.0001)return;
        double last=0;
        for(int i=0;i<count-1;i++){
            double current=smooth[i];
            smooth[i]=.25*(last+2*current+smooth[i+1]);last=current;
        }
        int limit=Math.Min(MaxLag,count/2);
        // Positive deviations suppress sustained notes. Normalize each lag by overlap energy.
        for(int lag=8;lag<=limit;lag++){
            double xy=0,xx=0,yy=0;
            for(int x=lag;x<count;x++){
                double a=smooth[x],b=smooth[x-lag];
                xy+=a*b;xx+=a*a;yy+=b*b;
            }
            corr[lag]=xy/Math.Sqrt(xx*yy+1e-12);
        }
        double At(double lag){
            int k=(int)lag;
            if(k<8 || k>=limit)return 0;
            double x=lag-k;
            // Cubic interpolation of the correlation peak between analysis hops.
            if(k<9 || k+2>limit)return corr[k]+x*(corr[k+1]-corr[k]);
            double a=corr[k-1],b=corr[k],c=corr[k+1],d=corr[k+2];
            return b+.5*x*(c-a+x*(2*a-5*b+4*c-d+x*(3*(b-c)+d-a)));
        }
        for(int bpm=60;bpm<=210;bpm++){
            double p=60/(bpm*dt);
            if(band>0 && bpm<=105){
                double sync=Math.Min(At(.5*p),(At(.25*p)+At(.75*p))*.5);
                subdivisions[bpm]=Math.Max(subdivisions[bpm],band==1?.9*sync:sync);
            }
            double score=.5*At(p)+.25*At(2*p)+.15*At(3*p)+.1*At(4*p);
            // Reject half-time aliases when the intervening beats are equally strong.
            score-=.22*At(.5*p);
            if(8*p+2<limit)score=.8*score+.12*At(8*p)+.08*At(6*p);
            double prior=Math.Log2(bpm/120d)/.8;
            scores[bpm]+=(.88+.12*Math.Exp(-.5*prior*prior))*(band==0?.58:band==1?.29:.13)*Math.Max(0,score-.12);
        }
    }
}