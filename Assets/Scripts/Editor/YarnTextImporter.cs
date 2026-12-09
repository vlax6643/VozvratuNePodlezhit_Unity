using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Polka.EditorTools
{
    // DECISION: пакет Yarn Spinner не ставим (совместимость с Unity 6.6 не проверена).
    // Файл .yarn импортируется как обычный TextAsset и разбирается собственным
    // мини-парсером (Polka.Dialogue.YarnScript). Если позже поставить Yarn Spinner —
    // удалить этот импортёр, чтобы не было конфликта по расширению.
    [ScriptedImporter(1, "yarn")]
    public sealed class YarnTextImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var text = new TextAsset(File.ReadAllText(ctx.assetPath));
            ctx.AddObjectToAsset("text", text);
            ctx.SetMainObject(text);
        }
    }
}
