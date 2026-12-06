using HarmonyLib;
using Verse;

namespace RestrictUndrawnApparel
{
    public class RestrictUndrawnApparelMod : Mod
    {
        public RestrictUndrawnApparelMod(ModContentPack pack) : base(pack)
        {
            new Harmony("RestrictUndrawnApparelMod").PatchAll(System.Reflection.Assembly.GetExecutingAssembly());
        }
    }
}