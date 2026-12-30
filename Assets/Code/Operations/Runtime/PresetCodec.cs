using System;
using System.Globalization;
using System.Linq;

namespace Kocp.Operations
{
    // Stable, bounded versioned local profile format; only numeric table identities are persisted.
    public static class PresetCodec
    {
        public static string Encode(LoadoutPreset p)
        {
            return "1|"+string.Join(",",new[]{p.ClassId,p.PrimaryId,p.SecondaryId,p.HeavyRoundId,p.SkillId})+"|"+
                string.Join(",",p.Modules)+"|"+string.Join(";",p.PrimaryAttachments.Select(a=>string.Join(",",a)))+"|"+
                string.Join(";",p.SecondaryAttachments.Select(a=>string.Join(",",a)));
        }
        static int[] Integers(string text)=>text.Length==0?Array.Empty<int>():text.Split(',').Select(s=>int.Parse(s,NumberStyles.None,CultureInfo.InvariantCulture)).ToArray();
        public static bool TryDecode(string text,Catalog catalog,out LoadoutPreset preset)
        {
            preset=null;if(string.IsNullOrWhiteSpace(text)||text.Length>8192)return false;
            try
            {
                var parts=text.Split('|');if(parts.Length!=5||parts[0]!="1")return false;
                var ids=Integers(parts[1]);if(ids.Length!=5)return false;
                var p=new LoadoutPreset{ClassId=ids[0],PrimaryId=ids[1],SecondaryId=ids[2],HeavyRoundId=ids[3],SkillId=ids[4],Modules=Integers(parts[2]),
                    PrimaryAttachments=parts[3].Split(';').Select(Integers).ToArray(),SecondaryAttachments=parts[4].Split(';').Select(Integers).ToArray()};
                if(p.Validate(catalog).Length!=0)return false;preset=p;return true;
            }
            catch(Exception e) when(e is FormatException||e is OverflowException||e is ArgumentException){return false;}
        }
    }
}
