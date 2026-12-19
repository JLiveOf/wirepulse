namespace WirePulse;

// Three onset envelopes at the analyzer hop rate. No PCM or metadata is retained here.
internal sealed class Centurion
{
    const int Capacity=720, MaxLag=293;
    readonly double[,] history=new double[3,Capacity];
    readonly double[] previous=new double[64], scores=new double[211], votes=new double[211], corr=new double[MaxLag+1];
    int count, cursor, countdown, agreement, candidate;
    double quiet;
    internal double Bpm {get; private set;}
    internal double Confidence {get; private set;}
    internal bool Locked {get; private set;}

    internal void Reset()
    {
        count=cursor=countdown=agreement=candidate=0;
        Bpm=Confidence=quiet=0;
        Locked=false;
        Array.Clear(previous);
        Array.Clear(votes);
    }

    internal void Feed(double[] bands,double[] upper,double dt,bool identified)
    {
        if(Locked)return;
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
        if(quiet>2){Reset();return;}
        Push(bass,mid,high,dt,identified);
    }

    internal void Push(double bass,double mid,double high,double dt,bool identified)
    {
        history[0,cursor]=Math.Sqrt(bass);
        history[1,cursor]=Math.Sqrt(mid);
        history[2,cursor]=Math.Sqrt(high);
        cursor=(cursor+1)%Capacity;
        count=Math.Min(Capacity,count+1);
        if(count<360 || --countdown>0)return;
        countdown=120;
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
        if(best<=105 && scores[2*best]>.08 && subdivisions[best]>.38)best*=2;
        if(strength<.12){agreement=0;return;}
        agreement=Math.Abs(best-candidate)<=1?agreement+1:1;
        candidate=best;
        Confidence=Math.Min(.96,.25+strength*.8+Math.Min(agreement,6)*.05);
        if(Bpm==0 || agreement>=2)Bpm=best;
        Locked=identified && agreement>=7 && strength>.25;
    }

    readonly double[] subdivisions=new double[106];
    void Accumulate(int band,double dt)
    {
        double mean=0;
        for(int i=0;i<count;i++)mean+=history[band,i];
        mean/=count;
        if(mean<.003)return;
        int limit=Math.Min(MaxLag,count/2);
        // Positive deviations suppress sustained notes. Normalize each lag by overlap energy.
        for(int lag=8;lag<=limit;lag++){
            double xy=0,xx=0,yy=0;
            int x=cursor-1;if(x<0)x=Capacity-1;
            int y=x-lag;if(y<0)y+=Capacity;
            for(int i=lag;i<count;i++){
                double a=Math.Max(0,history[band,x]-mean),b=Math.Max(0,history[band,y]-mean);
                xy+=a*b;xx+=a*a;yy+=b*b;
                if(--x<0)x=Capacity-1;
                if(--y<0)y=Capacity-1;
            }
            corr[lag]=xy/Math.Sqrt(xx*yy+1e-12);
        }
        double At(double lag){
            int k=(int)lag;
            if(k<8 || k>=limit)return 0;
            return corr[k]+(lag-k)*(corr[k+1]-corr[k]);
        }
        for(int bpm=60;bpm<=210;bpm++){
            double p=60/(bpm*dt);
            if(band==2 && bpm<=105)
                subdivisions[bpm]=Math.Min(At(.5*p),(At(.25*p)+At(.75*p))*.5);
            double score=.5*At(p)+.25*At(2*p)+.15*At(3*p)+.1*At(4*p);
            // Reject half-time aliases when the intervening beats are equally strong.
            score-=.22*At(.5*p);
            scores[bpm]+=(band==0?.58:band==1?.29:.13)*Math.Max(0,score-.12);
        }
    }
}