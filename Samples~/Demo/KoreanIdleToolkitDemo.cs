using System.IO;
using UnityEngine;
using KoreanIdleToolkit;

/// <summary>Attach to any GameObject and press Play. Results are printed to the Console. Press Space to test the fade.</summary>
public class KoreanIdleToolkitDemo : MonoBehaviour
{
    private void Start()
    {
        // 1. Korean big numbers
        Debug.Log(KoreanNumber.Format(17225000L));   // 1,722만
        Debug.Log(KoreanNumber.Format(352000000L));  // 3.52억
        Debug.Log(KoreanNumber.Format(59018000d));   // 5,902만

        // 2. Nickname validation
        var result = NicknameValidator.Validate("  용사 123 ");
        Debug.Log(result.IsValid + " / " + result.NormalizedName + " / " + result.KoreanMessage(2, 12));

        // 3. Crash-safe save file (you choose the format; here a simple version prefix)
        string path = Path.Combine(Application.persistentDataPath, "demo-save.txt");
        var save = new SafeSaveFile(path, payload =>
            payload != null && payload.StartsWith("v1:") ? SavePayloadCheck.Valid : SavePayloadCheck.Invalid);
        save.TrySave("v1:gold=1000");
        string loaded;
        if (save.TryLoad(out loaded)) Debug.Log("Loaded: " + loaded);
    }

    private void Update()
    {
        // 4. Screen fade: call it on the frame you switch screens.
        if (Input.GetKeyDown(KeyCode.Space)) ScreenFader.Reveal(0.1f, 0.4f);
    }
}
