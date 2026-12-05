#if UNITY_EDITOR
using UnityEditor;
[InitializeOnLoad]
internal static class RunTappyValidationOnce
{
    static RunTappyValidationOnce()
    {
        EditorApplication.delayCall += () =>
        {
            const string marker = "Library/RunTappyValidation";
            if (!System.IO.File.Exists(marker)) return;
            System.IO.File.Delete(marker);
            TappyTale.LevelEditor.LevelEditorValidation.Run();
        };
    }
}
#endif
