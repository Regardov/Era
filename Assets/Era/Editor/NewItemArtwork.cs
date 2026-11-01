using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
namespace Era.Editor
{
    public static class NewItemArtwork
    {
        [Serializable]public sealed class Record{public string item,kind,source,sha256,runtimeSha256;public int[] rect;}
        [Serializable]public sealed class Manifest{public string version;public Record[] items;}
        public const string Root="ArtSource/Items/v0.31/";
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        public static void Prepare()
        {
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Root+"manifest.json"));
            if(manifest.items.Length!=116||manifest.items.Count(r=>r.kind=="provided")!=50||manifest.items.Count(r=>r.kind=="generated")!=66)throw new Exception("Expected 50 supplied and 66 generated item icons");
            Directory.CreateDirectory("Assets/Era/Resources/Items/v031");Directory.CreateDirectory(Root+"Runtime");
            foreach(var entry in manifest.items)
            {
                if(!Enum.TryParse<ItemId>(entry.item,out var id)||!ItemCatalog.IsAvailable((int)id))throw new Exception("Unexpected artwork ID "+entry.item);
                var bytes=File.ReadAllBytes(Root+entry.source);if(Hash(bytes)!=entry.sha256)throw new Exception("Source artwork hash mismatch "+entry.item);
                var source=new Texture2D(2,2,TextureFormat.RGBA32,false);var output=new Texture2D(256,256,TextureFormat.RGBA32,false);
                try
                {
                    if(!source.LoadImage(bytes))throw new Exception("Cannot decode "+entry.item);
                    source.wrapMode=TextureWrapMode.Clamp;
                    int x=0,y=0,w=source.width,h=source.height;
                    if(entry.rect!=null&&entry.rect.Length==4){x=entry.rect[0];w=entry.rect[2];h=entry.rect[3];y=source.height-entry.rect[1]-h;}
                    if(x<0||y<0||w<1||h<1||x+w>source.width||y+h>source.height)throw new Exception("Invalid source rectangle "+entry.item);
                    var pixels=source.GetPixels32();int minX=x+w,minY=y+h,maxX=x,maxY=y;
                    for(int yy=y;yy<y+h;yy++)for(int xx=x;xx<x+w;xx++)if(pixels[yy*source.width+xx].a>4){minX=Math.Min(minX,xx);minY=Math.Min(minY,yy);maxX=Math.Max(maxX,xx);maxY=Math.Max(maxY,yy);}
                    if(minX>maxX||minY>maxY)throw new Exception("Empty source icon "+entry.item);
                    float scale=216f/Mathf.Max(maxX-minX+1,maxY-minY+1);int width=Mathf.Max(1,Mathf.RoundToInt((maxX-minX+1)*scale)),height=Mathf.Max(1,Mathf.RoundToInt((maxY-minY+1)*scale));
                    var result=new Color32[256*256];int left=(256-width)/2,bottom=(256-height)/2;
                    for(int yy=0;yy<height;yy++)for(int xx=0;xx<width;xx++)
                    {
                        Color32 color=source.GetPixelBilinear((minX+(xx+.5f)/scale)/source.width,(minY+(yy+.5f)/scale)/source.height);
                        if(color.a<=4)color=new Color32(0,0,0,0);result[(bottom+yy)*256+left+xx]=color;
                    }
                    output.SetPixels32(result);output.Apply(false,false);var png=output.EncodeToPNG();entry.runtimeSha256=Hash(png);
                    string path="Assets/Era/Resources/Items/v031/"+entry.item+".png";
                    if(!File.Exists(path)||!File.ReadAllBytes(path).SequenceEqual(png))File.WriteAllBytes(path,png);
                    File.WriteAllBytes(Root+"Runtime/"+entry.item+".png",png);
                }
                finally{UnityEngine.Object.DestroyImmediate(source);UnityEngine.Object.DestroyImmediate(output);}
            }
            File.WriteAllText(Root+"runtime-manifest.json",JsonUtility.ToJson(manifest,true));AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach(var entry in manifest.items)
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath("Assets/Era/Resources/Items/v031/"+entry.item+".png");
                if(importer.alphaIsTransparency&&importer.isReadable&&!importer.mipmapEnabled&&importer.maxTextureSize==256&&importer.textureCompression==TextureImporterCompression.Uncompressed&&importer.npotScale==TextureImporterNPOTScale.None)continue;
                importer.textureType=TextureImporterType.Default;importer.sRGBTexture=true;importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.alphaIsTransparency=true;importer.isReadable=true;importer.mipmapEnabled=false;importer.npotScale=TextureImporterNPOTScale.None;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=256;importer.SaveAndReimport();
            }
        }
    }
}
