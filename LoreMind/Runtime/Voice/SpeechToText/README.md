# LoreMind Speech-to-Text

Optional speech-to-text (STT) transcription for LoreMind. Uses local Whisper for privacy-preserving voice input.

## Quick Start

1. **Enable STT** in LoreMind Control Panel > Voice tab

2. **Install whisper.unity** via Package Manager > + > Add package from git URL:
   `https://github.com/Macoron/whisper.unity.git?path=/Packages/com.whisper.unity#529a628a915a97799e89e061af9cb7c71407124d`
   (The `LOREMIND_WHISPER` define is added automatically)

3. **Use LoreMindVoiceInput** component:

```csharp
using Peek.LoreMind.Voice;

public class VoiceToNPC : MonoBehaviour
{
    [SerializeField] private LoreMindVoiceInput voiceInput;
    [SerializeField] private LoreMindNPC npc;

    void Start()
    {
        // Subscribe to transcription events
        voiceInput.OnTranscription.AddListener(OnTranscribed);
    }

    void OnTranscribed(string text)
    {
        Debug.Log($"Player said: {text}");
        // Send to NPC for AI response
        npc.Respond(text);
    }
}
```

## Capture Modes

### Push-to-Talk (Default)
Hold a key to capture speech:
```csharp
voiceInput.PushToTalk = true;
voiceInput.PushToTalkKey = KeyCode.V;
// OnTranscription fires when key released
```

### Manual Control
Call methods directly:
```csharp
voiceInput.PushToTalk = false;

// In your input handler:
voiceInput.StartCapture();
// ... user speaks ...
voiceInput.StopCapture();
// OnTranscription fires after processing
```

## Async Alternative

For developers who prefer async/await:
```csharp
async void CapturePlayerSpeech()
{
    string text = await voiceInput.CaptureAndTranscribeAsync(3f); // 3 second capture
    if (string.IsNullOrEmpty(text))
        return; // nothing usable: no speech, a failure (both raised OnError), or a capture shorter than the minimum duration (no event)

    Debug.Log($"Player said: {text}");

    var response = await npc.RespondAsync(text); // never null
    if (response.success)
        Debug.Log($"NPC replied: {response.response}");
}
```

## Auto-Response to NPC

Wire voice input directly to an NPC without code:

1. Add LoreMindVoiceInput and LoreMindNPC to the same GameObject
2. Set the **Target NPC** field to the LoreMindNPC component
3. Transcriptions will automatically be sent to the NPC

## Features

- **Local processing** - Whisper runs on device, no cloud required
- **Push-to-talk** - Built-in keyboard support
- **Minimum duration filter** - Ignores accidental taps (no event)
- **Text length filter** - Text shorter than the minimum length counts as "No speech was recognized" (`OnError`)

## Performance Notes

- Whisper transcription is CPU-intensive during processing
- Use push-to-talk to control when transcription occurs
- Consider showing a UI indicator during transcription

## Important Notes

- Voice input is **completely optional** - LoreMindNPC works with text input
- STT is disabled by default - enable in Control Panel
- Requires [whisper.unity](https://github.com/Macoron/whisper.unity) package (installed separately via UPM)
