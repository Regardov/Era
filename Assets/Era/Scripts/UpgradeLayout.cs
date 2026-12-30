using UnityEngine;
namespace Era
{
    public sealed class UpgradeLayout
    {
        public Rect panel,title,subtitle,footer;
        public Rect[] cards;
        static readonly UpgradeLayout[,] cached=new UpgradeLayout[6,2];
        public static UpgradeLayout Create(int count,bool online)
        {
            count=Mathf.Clamp(count,1,5);int mode=online?1:0;
            if(cached[count,mode]!=null)return cached[count,mode];
            var layout=new UpgradeLayout{cards=new Rect[count]};cached[count,mode]=layout;
            if(online)
            {
                layout.panel=new Rect(1214,235,362,Mathf.Max(420,116+count*104));
                layout.title=new Rect(1232,248,326,49);layout.subtitle=new Rect(1232,298,326,22);
                for(int i=0;i<count;i++)layout.cards[i]=new Rect(1226,331+i*104,338,98);
                return layout;
            }
            bool multiple=count>4;int cols=count==4?4:3;
            float width=cols==4?290:350,gap=20,top=multiple?242:321;
            layout.panel=multiple?new Rect(210,107,1180,700):new Rect(160,206,1280,471);
            layout.title=new Rect(250,multiple?130:232,1100,38);
            layout.subtitle=new Rect(250,multiple?177:276,1100,44);
            layout.footer=new Rect(250,multiple?752:620,1100,26);
            for(int i=0;i<count;i++)
            {
                int row=i/cols,inRow=Mathf.Min(cols,count-row*cols);
                float start=800-(inRow*width+(inRow-1)*gap)/2;
                layout.cards[i]=new Rect(start+i%cols*(width+gap),top+row*252,width,multiple?236:268);
            }
            return layout;
        }
    }
}
