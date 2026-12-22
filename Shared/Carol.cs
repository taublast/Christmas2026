using DrawnUi.Audio;
using TrackerBlazor.Tracker;
using static System.MathF;

namespace Christmas;

// Original tracker arrangement of J. Pierpont's Jingle Bells.
// Oscillators and envelopes generate all samples locally, including release tails.
static class Carol
{
    const int Rate=ModSong.SampleRate,Channels=6;

    static Instrument Sound(string name,float duration,int volume,Func<float,float> voice)
    {
        var pcm=new float[(int)(Rate*duration)];
        for(int i=0;i<pcm.Length;i++)
            pcm[i]=Math.Clamp(voice(i/(float)Rate)*Min(1,i/28f)*Min(1,(pcm.Length-i)/300f),-1,1);
        return new(name,Sample.FromFrames(pcm,AudioLayout.Mono,Rate),volume,0);
    }

    public static ModSong Arrange()
    {
        const float root=Rate/32f;
        var random=new Random(25);

        float Wave(float t,float ratio)=>Sin(Tau*root*ratio*t);

        var bank=new Instrument?[32];
        bank[1]=Sound("Glass bells",3,44,t=>
            (.53f*Wave(t,1)+.22f*Wave(t,1.004f))*Exp(-2.1f*t)+
            (.26f*Wave(t,2.01f)+.13f*Wave(t,3.94f))*Exp(-6*t));
        bank[2]=Sound("Velvet bass",.55f,39,t=>
            (.61f*Wave(t,1)+.19f*Wave(t,2)+.08f*Wave(t,3))*Exp(-4*t));
        bank[3]=Sound("Crystal chip",.65f,25,t=>
            (1-4*Abs(t*root-Floor(t*root)-.5f))*Exp(-6*t));
        bank[4]=Sound("Kick",.48f,46,t=>Sin(Tau*(52*t+3.7f*(1-Exp(-32*t))))*Exp(-10*t));
        bank[5]=Sound("Brushed snare",.26f,29,t=>
            (random.NextSingle()*2-1)*Exp(-18*t)+.32f*Wave(t,.69f)*Exp(-24*t));
        bank[6]=Sound("Sleigh bells",.29f,16,t=>
            (Wave(t,10.2f)+.65f*Wave(t,12.62f)+.31f*Wave(t,14.8f))*Exp(-23*t));
        bank[7]=Sound("Pulse",1.6f,15,t=>
            (Wave(t,1)+.33f*Wave(t,3)+.2f*Wave(t,5))*Exp(-3*t));
        int[][] melody=[
            [4,4,4,-1],[4,4,4,-1],[4,7,0,2],[4,-1,-1,-1],
            [5,5,5,5],[5,4,4,4],[4,2,2,4],[2,-1,7,-1],
            [4,4,4,-1],[4,4,4,-1],[4,7,0,2],[4,-1,-1,-1],
            [5,5,5,5],[5,4,4,4],[7,7,5,2],[0,-1,-1,-1]];
        int[] roots=[0,0,0,0,5,0,7,7,0,9,0,0,5,0,7,0];
        var patterns=new Cell[4][];
        for(int p=0;p<4;p++)patterns[p]=new Cell[Channels*64];
        for(int bar=0;bar<16;bar++){
            int key=roots[bar];

            void Note(int r,int ch,int pitch,int sound,int fx=0,int arg=0)=>
                patterns[bar/4][(bar%4*16+r)*Channels+ch]=new(ModSong.Period(pitch),sound,fx,arg);

            for(int beat=0;beat<4;beat++){
                int n=melody[bar][beat],row=beat*4;
                if(n>=0){
                    Note(row,0,24+n,1);
                    Note(row+3,4,24+n,1,12,9);
                    if(bar>=8)Note(row,5,12+n,7);
                }
                if(bar>=2)Note(row,1,key+(beat==2?7:0),2);
                if(bar>=4&&bar<15){
                    Note(row,3,12,beat%2==0?4:5);
                    Note(row+2,3,12,6);
                }
                Note(row,2,12+key,3);
                Note(row+2,2,12+key+(beat%2==1?7:key==9?3:4),3);
            }
        }
        return new ModSong{
            Title="Solstice",
            Instruments=bank,
            Patterns=patterns,
            Channels=Channels,
            Order=[0,1,2,3]
        };
    }
}
