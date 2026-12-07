using System.Text;

namespace ThingVCS7800.WebStudio.Graphics;

public static class MariaSpriteImages
{
    public static void Paste(MariaSpriteSheet sheet, int index, RgbImage image)
    {
        sheet.Validate(); var sprite = sheet.Sprites[index];
        if (image.Width != sprite.DisplayWidth || image.Height != sprite.Height) throw new InvalidDataException("Clipboard dimensions must match the sprite; no cropping or resampling");
        int displayByte = MariaModeCodec.Width(sprite.Mode) * MariaModeCodec.Scale(sprite.Mode);
        uint[,] colors = new uint[256,displayByte];
        for (int value=0;value<256;value++) for(int x=0;x<displayByte;x++)
            colors[value,x]=(uint)ThingVCS.Maria.ApproximateArgb(sheet.Palette.ColorForIndex(MariaModeCodec.RegisterIndex((byte)value,x/MariaModeCodec.Scale(sprite.Mode),sprite.Palette,sprite.Mode))) & 0xffffff;
        var result=new byte[sprite.Data.Length];
        for(int y=0;y<sprite.Height;y++)for(int column=0;column<sprite.WidthBytes;column++)
        {
            long best=long.MaxValue; int candidate=0;
            for(int value=0;value<256;value++)
            {
                long score=0;
                for(int x=0;x<displayByte;x++)
                {
                    uint source=image[column*displayByte+x,y];
                    if(source>>24<128)source=(uint)ThingVCS.Maria.ApproximateArgb(sheet.Palette.Colors[0]);
                    uint target=colors[value,x];
                    int r=(int)(source>>16&255)-(int)(target>>16&255),g=(int)(source>>8&255)-(int)(target>>8&255),b=(int)(source&255)-(int)(target&255);
                    score+=r*r+g*g+b*b;
                }
                if(score<best){best=score;candidate=value;}
            }
            result[y*sprite.WidthBytes+column]=(byte)candidate;
        }
        sprite.Data=result;
    }
    public static string Assembly(MariaSpriteSheet sheet)
    {
        sheet.Validate();var text=new StringBuilder("; MARIA sprite bytes: scanline-major, no fixed CPU placement.\n");
        foreach(var sprite in sheet.Sprites)
        {
            text.AppendLine($"{sprite.Name}_width = {sprite.WidthBytes}\n{sprite.Name}_height = {sprite.Height}\n{sprite.Name}_palette = {sprite.Palette}\n{sprite.Name}:");
            for(int y=0;y<sprite.Height;y++)text.AppendLine("    .byte "+string.Join(",",sprite.Data.Skip(y*sprite.WidthBytes).Take(sprite.WidthBytes).Select(b=>$"${b:X2}")));
        }
        foreach(var animation in sheet.Animations)
        {
            text.AppendLine($"{animation.Name}_speed = {animation.Speed}\n{animation.Name}_count = {animation.Frames.Count}\n{animation.Name}:");
            text.AppendLine("    .word "+string.Join(",",animation.Frames.Select(f=>sheet.Sprites[f].Name)));
        }
        return text.ToString();
    }
}
