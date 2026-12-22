// PALA IADS. Adapted from RValeWorks' Ifrit AAM-30 exhaust, 0.1.7.
// Copyright (c) 2026 RValeWorks. MIT. See LICENSE.Resolute.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Pala.Visual
{
    // Axial distance and radius in metres. A profile stores light per metre,
    // independent of the viewing angle. Both stacks integrate the same field.
    internal static class AamVolume
    {
        internal const int W=512,H=160,Levels=32;
        internal const float Length=3.42f,Radius=1.05f,Step=.09f,Peak=64f;
        static double Smooth(double a,double b,double v)
        {
            double t=Math.Min(1,Math.Max(0,(v-a)/(b-a)));
            return t*t*(3-2*t);
        }

#if PALA_BAKE_CONE
        static readonly double[] edge={-.229,.221,.711,1.164,1.576};
        static readonly double[] size={.45,.490,.453,.412,.361};
        static double Sq(double x)=>x*x;
        internal static void Field(double z,double r,double hot,double e,out double red,out double green,out double blue)
        {
            red=green=blue=0;
            double t=z/((1.84+.918*hot)*(1+.215*e));
            if(t>=1 || t<0) return;
            double radius=.066+(.14+.26*e*e)*z/(1+t*t*(.42+.65*e*e));
            double x=r/radius;
            if(x>1.48) return;
            double gas=Math.Exp(-3.15*x*x)*(1-Smooth(.98,1.34,x))*.47;
            double centre=Math.Exp(-6*Sq(x*x))*(.77-.43*Smooth(0,.37,z));
            double s=z/((.78+.22*hot)*(1+.55*e));
            int i=s<.221?0:s<.711?1:s<1.164?2:s<1.576?3:4;
            double q=(s-edge[i])/size[i],front=0;
            double amp=(1-Smooth(.02,.61-.06*i,e))*Math.Exp(-.19*i);
            if(q<1 && amp>.0001)
            {
                double tip=Math.Abs(2*q-1),outer=.062+.016*i+.016*Math.Min(i,1);
                double cell=outer+(.013+.004*i-outer)*tip, shell=.006+.0025*i;
                double band=Math.Exp(-Sq((r-cell)/shell));
                double cone=1-Smooth(cell-1.5*shell,cell+1.5*shell,r);
                double cap=Math.Exp(-Sq((q-.5)/.074)-Sq(r/(.038+.005*i)));
                double level=.58+.64*Smooth(.39,.61,q);
                front=amp*((.99*band+.79*cone)*level*(1-Smooth(.75,1,tip))+.4*cap);
            }
            double scale=(.69+.31*hot)*Sq(1-t)*(1-.45*e*t)*(1-Smooth(1.05,1.48,x))/radius;
            red=(gas+centre+front)*scale;
            green=(.57*gas+(.91-.38*t)*centre+.93*front)*scale;
            blue=(.16*gas+(.68-.47*t)*centre+.76*front)*scale;
        }

        static byte Encode(double value)=>(byte)Math.Min(255,Math.Round(255*value));
        internal static byte[] Sample(int hot,int level)
        {
            var bytes=new byte[W*H*4];
            for(int y=0;y<H;y++) for(int x=0;x<W;x++)
            {
                Field(x*(double)Length/(W-1),y*(double)Radius/(H-1),hot,(double)level/Levels,
                    out double red,out double green,out double blue);
                if(red<=0) continue;
                if(red>Peak) throw new InvalidDataException("PALA density exceeds texture range");
                // Split intensity between colour and alpha to keep dim tails.
                int j=(y*W+x)*4;
                double a=Math.Sqrt(red/Peak);
                bytes[j]=bytes[j+3]=Encode(a);
                bytes[j+1]=Encode(a*green/red);
                bytes[j+2]=Encode(a*blue/red);
            }
            return bytes;
        }

        internal static void Bake(string path)
        {
            using(var writer=new GZipStream(File.Create(path),CompressionLevel.Optimal))
                for(int hot=0;hot<=1;hot++) for(int i=0;i<=Levels;i++)
                {
                    var data=Sample(hot,i);
                    writer.Write(data,0,data.Length);
                }
        }

#endif
        internal sealed class Stack
        {
            public readonly List<float> vertices=new List<float>();
            public readonly List<int> indices=new List<int>();
            internal int Add(double x,double y,double z,double r,double dz)
            {
                int n=vertices.Count/6;
                vertices.Add((float)x); vertices.Add((float)y); vertices.Add(-(float)z);
                vertices.Add((float)((.5+z/Length*(W-1))/W));
                vertices.Add((float)((.5+r/Radius*(H-1))/H));
                vertices.Add((float)(dz/Step));
                return n;
            }
            internal void Face(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
        }

        internal static Stack Side()
        {
            // More integration planes near the axis resolve the narrow fronts.
            const int planes=26,rows=24;
            var mesh=new Stack();
            for(int k=-planes;k<planes;k++)
            {
                double a=Radius*k*Math.Abs(k)/(planes*planes);
                double b=Radius*(k+1)*Math.Abs(k+1)/(planes*planes);
                double x=(a+b)*.5;
                for(int j=-rows;j<=rows;j++)
                {
                    double y=Radius*j*Math.Abs(j)/(rows*rows);
                    double r=Math.Sqrt(x*x+y*y);
                    int p=mesh.Add(x,y,0,r,b-a);
                    mesh.Add(x,y,Length,r,b-a);
                    if(j==-rows) continue;
                    mesh.Face(p-2,p-1,p); mesh.Face(p,p-1,p+1);
                }
            }
            return mesh;
        }

        internal static Stack Rear()
        {
            const int planes=192,sides=32;
            var mesh=new Stack();
            double dz=(double)Length/planes;
            for(int k=0;k<planes;k++)
            {
                double z=(k+.5)*dz;
                double radius=Math.Min(Radius,(.066+.4*z)*1.48);
                int c=mesh.Add(0,0,z,0,dz);
                for(int i=0;i<sides;i++)
                {
                    double a=i*2*Math.PI/sides;
                    mesh.Add(radius*Math.Cos(a),radius*Math.Sin(a),z,radius,dz);
                    mesh.Face(c,c+1+i,c+1+(i+1)%sides);
                }
            }
            return mesh;
        }

        internal static void Resolve(float hot,float expansion,out int low,out int high,out float blend)
        {
            float k=Levels*Math.Min(1,Math.Max(0,expansion));
            if(hot>0 && hot<1)
            {
                low=(int)Math.Round(k);
                high=low+Levels+1;
                blend=hot;
                return;
            }
            int i=Math.Min((int)k,Levels-1);
            low=i+(hot>=1 ? Levels+1 : 0);
            high=low+1;
            blend=k-i;
        }

        internal static void Gain(float axial,float brightness,out float side,out float rear)
        {
            float a=Math.Min(1,Math.Abs(axial));
            float blend=(float)Smooth(.75,.93,a);
            float scale=brightness*(float)(1-.47*Smooth(.60,1,a))*Peak*Step;
            side=scale*(1-blend)/(float)Math.Sqrt(Math.Max(1e-6,1-a*a));
            rear=scale*blend/Math.Max(a,.001f);
        }
    }
}
