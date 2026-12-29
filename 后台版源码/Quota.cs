using System;
using System.Drawing;
using System.IO;
using System.Globalization;
using System.Threading;

static class DashSetting {
    internal static string FileName {get{return Path.Combine(Settings.folder,"冲刺时长.txt");}}
    internal static int Read(int original){
        if(!File.Exists(FileName))return original;
        int n;
        return int.TryParse(File.ReadAllText(FileName).Trim(),out n)&&n>=0&&n<=600?n:original;
    }
    internal static void Save(int seconds){
        if(seconds<0||seconds>600)throw new ArgumentOutOfRangeException("seconds");
        File.WriteAllText(FileName,seconds.ToString(CultureInfo.InvariantCulture));
    }
}

// 在归一化的闪击对话框里读第二行蓝色说明中唯一的黄色数字。
static class Quota {
    const int W=6,H=9;
    static readonly string[] patterns={
        "011110/110011/100001/100001/100001/100001/100001/110011/011110",
        "001100/011100/001100/001100/001100/001100/001100/001100/011110",
        "011110/100011/000011/000011/000110/001100/011000/110000/111111",
        "011100/100110/000110/000110/001100/000110/000010/000010/111110",
        "000110/001110/001110/010110/010110/100110/111111/000110/000110",
        "111111/100000/100000/111100/000110/000011/000011/100110/011100",
        "000110/011000/010000/010000/011111/010001/010001/011001/001111",
        "011110/110011/100001/100001/100001/100001/100001/100001/011110",
        "000110/001110/000110/000110/000110/000110/000110/000110/001111",
        "011110/100011/000001/000001/000010/000100/001100/011000/111111",
        "011110/100011/000001/000011/001110/000011/000001/100011/011110",
        "000100/001100/001100/010100/100100/100100/111111/000100/000100",
        "111110/110000/110000/111100/000110/000010/000010/100110/111100",
        "001110/011000/110000/100000/111110/110011/100001/110011/011110"
    };
    static bool Gold(Color c){return c.R>110 && c.G>70 && c.R>c.B*1.5;}
    public static int Read(Bitmap b){
        int left=280,right=0,top=425,bottom=0,ink=0,blue=0;
        for(int y=401;y<=421;y++)for(int x=240;x<=280;x++){
            var c=b.GetPixel(x,y);
            if(c.B>105 && c.B>1.4*c.R)blue++;
            if(x<255||x>269||!Gold(c))continue;
            left=Math.Min(left,x);right=Math.Max(right,x);
            top=Math.Min(top,y);bottom=Math.Max(bottom,y);ink++;
        }
        if(blue<50||ink<8||ink>56||right-left<1||right-left>8||bottom-top<5||bottom-top>11)return -1;
        return Recognize(delegate(int x,int y){return Gold(b.GetPixel(left+x,top+y));},right-left+1,bottom-top+1);
    }
    static int Recognize(Func<int,int,bool> has,int width,int height){
        double[] scores=new double[7];
        for(int z=0;z<patterns.Length;z++){
            string[] rows=patterns[z].Split('/');
            int min=W,max=0;
            for(int y=0;y<H;y++)for(int x=0;x<W;x++)
                if(rows[y][x]=='1'){min=Math.Min(min,x);max=Math.Max(max,x);}
            double distance=0;
            for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                bool mask=rows[y][min+(2*x+1)*(max-min+1)/(2*W)]=='1';
                bool px=has((2*x+1)*width/(W*2),(2*y+1)*height/(H*2));
                if(mask!=px)distance++;
            }
            int n=z%7;
            scores[n]=Math.Max(scores[n],1.0-distance/(W*H));
        }
        int best=0;
        for(int i=1;i<7;i++)if(scores[i]>scores[best])best=i;
        if(scores[best]<.73)return -1;
        for(int i=0;i<7;i++)if(i!=best && scores[best]-scores[i]<.035)return -1;
        return best;
    }
}
