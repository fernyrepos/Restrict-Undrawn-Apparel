using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace RestrictUndrawnApparel
{
    public class BodyData
    {
        public List<BodyTypeDef> allowedBodyTypes = new List<BodyTypeDef>();
        public string cantReason;
    }

    [HarmonyPatch(typeof(EquipmentUtility), "CanEquip", [typeof(Thing), typeof(Pawn), typeof(string), typeof(bool)],
        [ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal])]
    public static class EquipmentUtility_CanEquip_Patch
    {
        private static Dictionary<ThingDef, BodyData> bodyDataCache = new Dictionary<ThingDef, BodyData>();
        private static Dictionary<(ThingDef, BodyTypeDef), bool> graphicApparelCache = new Dictionary<(ThingDef, BodyTypeDef), bool>();
        private static void Postfix(ref bool __result, Thing thing, Pawn pawn, ref string cantReason, bool checkBonded = true)
        {
            var apparel = thing as Apparel;
            if (apparel == null || apparel.WornGraphicPath.NullOrEmpty())
            {
                return;
            }
            var bodyData = GetBodyData(apparel);
            if (bodyData.allowedBodyTypes.Any() && !bodyData.allowedBodyTypes.Contains(pawn.story.bodyType))
            {
                cantReason = bodyData.cantReason;
                __result = false;
            }
        }

        public static BodyData GetBodyData(Apparel apparel)
        {
            if (bodyDataCache.TryGetValue(apparel.def, out var cachedData))
            {
                return cachedData;
            }
            var bodyData = new BodyData();
            if (!apparel.WornGraphicPath.NullOrEmpty())
            {
                var allBodyTypes = DefDatabase<BodyTypeDef>.AllDefsListForReading;
                foreach (var bodyType in allBodyTypes)
                {
                    if (TryGetGraphicApparel(apparel, bodyType))
                    {
                        bodyData.allowedBodyTypes.Add(bodyType);
                    }
                }
                var validBodyTypeNames = bodyData.allowedBodyTypes.Select(bt => bt.defName.ToLower()).ToList();
                bodyData.cantReason = "UnableToEquipApparelBodyType".Translate(string.Join(", ", validBodyTypeNames));
            }
            bodyDataCache[apparel.def] = bodyData;
            return bodyData;
        }

        public static bool TryGetGraphicApparel(Apparel apparel, BodyTypeDef bodyType)
        {
            if (bodyType == null)
            {
                Log.Error("Getting apparel graphic with undefined body type.");
                bodyType = BodyTypeDefOf.Male;
            }
            if (apparel.WornGraphicPath.NullOrEmpty())
            {
                return true;
            }
            var key = (apparel.def, bodyType);
            if (graphicApparelCache.TryGetValue(key, out var cachedResult))
            {
                return cachedResult;
            }
            string path = ((apparel.def.apparel.LastLayer != ApparelLayerDefOf.Overhead && apparel.def.apparel.LastLayer != ApparelLayerDefOf.EyeCover && !apparel.RenderAsPack() && !(apparel.WornGraphicPath == BaseContent.PlaceholderImagePath) && !(apparel.WornGraphicPath == BaseContent.PlaceholderGearImagePath)) ? (apparel.WornGraphicPath + "_" + bodyType.defName) : apparel.WornGraphicPath);
            if (path.NullOrEmpty() is false && ContentFinder<Texture2D>.Get(path + "_south", false) == null)
            {
                graphicApparelCache[key] = false;
                return false;
            }
            else if (!TextureHasVisibleContent(path + "_south"))
            {
                graphicApparelCache[key] = false;
                return false;
            }
            graphicApparelCache[key] = true;
            return true;
        }

        private static readonly Dictionary<string, bool> textureHasVisibleContentCache = new Dictionary<string, bool>();
        private static readonly Dictionary<string, Texture2D> readableTextureCache = new Dictionary<string, Texture2D>();
        private const float TransparencyThreshold = 0.01f;
        private const float BlacklistTransparencyThreshold = 0.99f;

        public static bool TextureHasVisibleContent(string texturePath)
        {
            if (textureHasVisibleContentCache.TryGetValue(texturePath, out var cachedResult))
            {
                return cachedResult;
            }
            Texture2D texture = ContentFinder<Texture2D>.Get(texturePath, false);
            if (texture == null)
            {
                textureHasVisibleContentCache[texturePath] = false;
                return false;
            }
            Texture2D readableTexture;
            if (texture.isReadable)
            {
                readableTexture = texture;
            }
            else
            {
                if (readableTextureCache.TryGetValue(texturePath, out var cachedReadableTexture))
                {
                    readableTexture = cachedReadableTexture;
                }
                else
                {
                    RenderTexture temporary = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.Default, RenderTextureReadWrite.Linear);
                    temporary.name = "MakeReadableTexture_Temp";
                    Graphics.Blit(texture, temporary);
                    RenderTexture active = RenderTexture.active;
                    RenderTexture.active = temporary;
                    readableTexture = new Texture2D(texture.width, texture.height);
                    readableTexture.ReadPixels(new Rect(0f, 0f, temporary.width, temporary.height), 0, 0);
                    readableTexture.Apply();
                    RenderTexture.active = active;
                    RenderTexture.ReleaseTemporary(temporary);
                    readableTextureCache[texturePath] = readableTexture;
                }
            }
            int totalPixels = readableTexture.width * readableTexture.height;
            int visiblePixels = 0;
            for (int i = 0; i < readableTexture.width; i++)
            {
                for (int j = 0; j < readableTexture.height; j++)
                {
                    Color pixel = readableTexture.GetPixel(i, j);
                    if (pixel.a > TransparencyThreshold)
                    {
                        visiblePixels++;
                    }
                }
            }
            float transparencyRatio = 1f - (float)visiblePixels / totalPixels;
            //Log.Message($"Texture '{texturePath}' transparency: {transparencyRatio * 100f:F2}%");
            bool hasVisibleContent = transparencyRatio < BlacklistTransparencyThreshold;
            textureHasVisibleContentCache[texturePath] = hasVisibleContent;
            return hasVisibleContent;
        }
    }
}
