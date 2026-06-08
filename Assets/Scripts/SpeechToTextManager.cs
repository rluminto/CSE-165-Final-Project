using System;
using System.Collections;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

public class SpeechToTextManager : MonoBehaviour
{
    [Header("Gemini Settings")]
    [SerializeField] private string apiKey = "";
    [SerializeField] private string model = "gemini-3.5-flash";
    [SerializeField] private string[] fallbackModels = { "gemini-2.5-flash" };
    [SerializeField] private int maxTranscriptRetries = 1;
    [SerializeField] private float retryDelaySeconds = 0.75f;
    [SerializeField] private int requestTimeoutSeconds = 25;

    [Header("Recording")]
    [SerializeField] private int maxRecordSeconds = 20;
    [SerializeField] private int sampleRate = 16000;
    [SerializeField] private OVRInput.Button controllerToggleButton = OVRInput.Button.One;

    [Header("Output")]
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private TMP_Text transcriptText;
    [SerializeField] private WhiteboardController statusWhiteboard;

    [Header("Optional Buttons")]
    [SerializeField] private Button startRecordButton;
    [SerializeField] private Button stopRecordButton;

    [Header("Feedback")]
    [SerializeField] private GeminiManager feedbackGeminiManager;
    [SerializeField] private bool sendTranscriptToFeedbackGemini = true;

    [Header("Debug")]
    [SerializeField] private bool verboseLogging = false;

    private AudioClip recordingClip;
    private string microphoneDevice;
    private bool isRecording;
    private bool isTranscribing;
    private string latestTranscript = "";

    public bool IsRecording => isRecording;
    public bool IsTranscribing => isTranscribing;

    private void Start()
    {
        if (IsBlank(apiKey))
        {
            apiKey = LoadEnvValue("GEMINI_API_KEY");
        }

        if (startRecordButton != null)
        {
            startRecordButton.onClick.AddListener(StartRecording);
        }

        if (stopRecordButton != null)
        {
            stopRecordButton.onClick.AddListener(StopRecordingAndTranscribe);
        }

        PickMicrophoneDevice();
        SetButtons(startEnabled: true, stopEnabled: false);
    }

    private void Update()
    {
        if (WasControllerTogglePressed())
        {
            ToggleRecording();
        }
    }

    public void ToggleRecording()
    {
        if (isTranscribing)
        {
            ShowStatus("Already transcribing. Please wait.");
            return;
        }

        if (isRecording)
        {
            StopRecordingAndTranscribe();
        }
        else
        {
            StartRecording();
        }
    }

    public void StartRecording()
    {
        if (isRecording)
        {
            ShowStatus("Already recording.");
            return;
        }

        if (IsBlank(apiKey))
        {
            ShowStatus("Missing Gemini API key. Add GEMINI_API_KEY to .env.");
            return;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            Permission.RequestUserPermission(Permission.Microphone);
            ShowStatus("Microphone permission requested. Press record again after allowing it.");
            return;
        }
#endif

        PickMicrophoneDevice();
        recordingClip = Microphone.Start(microphoneDevice, false, maxRecordSeconds, sampleRate);

        if (recordingClip == null)
        {
            ShowStatus("Could not start microphone recording.");
            return;
        }

        isRecording = true;
        SetButtons(startEnabled: false, stopEnabled: true);
        ShowTranscript("");
        ShowStatus("Listening...\nAnswer naturally, then press Record again.");
    }

    public void StopRecordingAndTranscribe()
    {
        if (!isRecording)
        {
            ShowStatus("Not currently recording.");
            return;
        }

        int recordedSamplePosition = Microphone.GetPosition(microphoneDevice);
        Microphone.End(microphoneDevice);

        isRecording = false;
        SetButtons(startEnabled: false, stopEnabled: false);

        if (recordingClip == null || recordedSamplePosition <= 0)
        {
            recordingClip = null;
            SetButtons(startEnabled: true, stopEnabled: false);
            ShowStatus("No audio captured. Try again.");
            return;
        }

        AudioClip trimmedClip = TrimAudioClip(recordingClip, recordedSamplePosition);
        recordingClip = null;

        byte[] wavBytes = ConvertAudioClipToWav(trimmedClip);
        StartCoroutine(SendAudioToGeminiForTranscript(wavBytes));
    }

    private IEnumerator SendAudioToGeminiForTranscript(byte[] wavBytes)
    {
        isTranscribing = true;
        ShowStatus("Transcribing...");

        string base64Audio = Convert.ToBase64String(wavBytes);
        string requestJson = BuildTranscriptionRequestJson(base64Audio);

        string rawResponse = "";
        long responseCode = 0;
        string requestError = "";
        string[] modelsToTry = BuildTranscriptionModelList();
        bool requestSucceeded = false;

        foreach (string modelName in modelsToTry)
        {
            string url = "https://generativelanguage.googleapis.com/v1beta/models/" + modelName + ":generateContent";

            for (int attempt = 1; attempt <= maxTranscriptRetries + 1; attempt++)
            {
                if (attempt > 1)
                {
                    ShowStatus("Transcribing...\nRetry " + attempt + "/" + (maxTranscriptRetries + 1));
                }
                else if (modelsToTry.Length > 1)
                {
                    ShowStatus("Transcribing...\nTrying " + modelName);
                }

                using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
                {
                    byte[] bodyRaw = Encoding.UTF8.GetBytes(requestJson);
                    request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.timeout = requestTimeoutSeconds;
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("x-goog-api-key", apiKey);

                    yield return request.SendWebRequest();

                    rawResponse = request.downloadHandler != null ? request.downloadHandler.text : "";
                    responseCode = request.responseCode;
                    requestError = request.error;

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        requestSucceeded = true;
                        model = modelName;
                        break;
                    }

                    Debug.LogWarning(
                        "Speech-to-text request failed on " + modelName +
                        ". HTTP Code: " + responseCode +
                        ", Unity Error: " + requestError);

                    if (verboseLogging && !IsBlank(rawResponse))
                    {
                        Debug.Log("Speech-to-text error response:\n" + rawResponse);
                    }
                }

                if (IsRetryableSpeechToTextError(responseCode) && attempt <= maxTranscriptRetries)
                {
                    yield return new WaitForSeconds(retryDelaySeconds * attempt);
                    continue;
                }

                break;
            }

            if (requestSucceeded)
            {
                break;
            }
        }

        if (!requestSucceeded)
        {
            ShowStatus(BuildSpeechToTextFailureMessage(responseCode, requestError));
            FinishTranscription();
            yield break;
        }

        if (verboseLogging)
        {
            Debug.Log("Raw Speech-to-Text Gemini Response:\n" + rawResponse);
        }

        string transcript;
        try
        {
            transcript = ParseTranscriptFromGeminiResponse(rawResponse);
        }
        catch (Exception exception)
        {
            Debug.LogError("Could not parse speech transcript: " + exception.Message);
            ShowStatus("Gemini responded, but transcript parsing failed.");
            FinishTranscription();
            yield break;
        }

        if (IsBlank(transcript))
        {
            ShowStatus("No transcript returned. Try recording again, and make sure Unity is using the microphone you expect.");
            FinishTranscription();
            yield break;
        }

        ShowTranscript("Transcript:\n" + transcript);
        ShowStatus("Transcript ready.\nPreparing coaching...");

        if (sendTranscriptToFeedbackGemini && feedbackGeminiManager != null)
        {
            feedbackGeminiManager.SubmitAnswer(transcript);
        }

        FinishTranscription();
    }

    private void FinishTranscription()
    {
        isTranscribing = false;
        SetButtons(startEnabled: true, stopEnabled: false);
    }

    private void PickMicrophoneDevice()
    {
        string[] devices = Microphone.devices;
        microphoneDevice = devices != null && devices.Length > 0 ? devices[0] : null;

        if (verboseLogging)
        {
            Debug.Log(IsBlank(microphoneDevice) ? "Using default microphone." : "Using microphone: " + microphoneDevice);
        }
    }

    private string[] BuildTranscriptionModelList()
    {
        var models = new System.Collections.Generic.List<string>();
        AddModelIfUnique(models, model);

        if (fallbackModels != null)
        {
            foreach (string fallbackModel in fallbackModels)
            {
                AddModelIfUnique(models, fallbackModel);
            }
        }

        return models.ToArray();
    }

    private void AddModelIfUnique(System.Collections.Generic.List<string> models, string modelName)
    {
        if (IsBlank(modelName))
        {
            return;
        }

        string trimmedModel = modelName.Trim();
        foreach (string existingModel in models)
        {
            if (string.Equals(existingModel, trimmedModel, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        models.Add(trimmedModel);
    }

    private string BuildTranscriptionRequestJson(string base64Audio)
    {
        const string prompt =
            "Generate a clean transcript of the speech in this audio. Return only JSON. " +
            "Do not use markdown. If there is no understandable speech, return an empty transcript.";

        return
            "{\n" +
            "  \"contents\": [{ \"parts\": [\n" +
            "    { \"text\": \"" + EscapeJsonString(prompt) + "\" },\n" +
            "    { \"inline_data\": { \"mime_type\": \"audio/wav\", \"data\": \"" + base64Audio + "\" } }\n" +
            "  ]}],\n" +
            "  \"generationConfig\": {\n" +
            "    \"responseMimeType\": \"application/json\",\n" +
            "    \"responseSchema\": {\n" +
            "      \"type\": \"OBJECT\",\n" +
            "      \"properties\": { \"transcript\": { \"type\": \"STRING\" } },\n" +
            "      \"required\": [\"transcript\"]\n" +
            "    },\n" +
            "    \"temperature\": 0.0,\n" +
            "    \"maxOutputTokens\": 512\n" +
            "  }\n" +
            "}";
    }

    private string ParseTranscriptFromGeminiResponse(string rawResponse)
    {
        SpeechGeminiApiResponse geminiResponse = JsonUtility.FromJson<SpeechGeminiApiResponse>(rawResponse);

        if (geminiResponse == null || geminiResponse.candidates == null || geminiResponse.candidates.Length == 0)
        {
            throw new Exception("Gemini returned no candidates.");
        }

        SpeechGeminiCandidate candidate = geminiResponse.candidates[0];
        if (candidate.content == null || candidate.content.parts == null || candidate.content.parts.Length == 0)
        {
            throw new Exception("Gemini candidate had no content parts.");
        }

        StringBuilder textBuilder = new StringBuilder();
        foreach (SpeechGeminiPart part in candidate.content.parts)
        {
            if (part != null && !part.thought && !IsBlank(part.text))
            {
                textBuilder.Append(part.text);
            }
        }

        string transcriptJson = CleanJson(textBuilder.ToString());

        if (verboseLogging)
        {
            Debug.Log("Clean Transcript JSON:\n" + transcriptJson);
        }

        SpeechTranscriptResult result = JsonUtility.FromJson<SpeechTranscriptResult>(transcriptJson);
        return result != null ? result.transcript : "";
    }

    private AudioClip TrimAudioClip(AudioClip clip, int samplesRecorded)
    {
        int channels = clip.channels;
        int frequency = clip.frequency;

        float[] fullData = new float[clip.samples * channels];
        clip.GetData(fullData, 0);

        int samplesToKeep = Mathf.Clamp(samplesRecorded * channels, 0, fullData.Length);
        float[] trimmedData = new float[samplesToKeep];
        Array.Copy(fullData, trimmedData, samplesToKeep);

        int trimmedSampleCount = Mathf.Max(1, samplesToKeep / channels);
        AudioClip trimmedClip = AudioClip.Create("TrimmedRecording", trimmedSampleCount, channels, frequency, false);
        trimmedClip.SetData(trimmedData, 0);

        return trimmedClip;
    }

    private byte[] ConvertAudioClipToWav(AudioClip clip)
    {
        float[] samples = new float[clip.samples * clip.channels];
        clip.GetData(samples, 0);

        byte[] audioBytes = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short sample = (short)(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue);
            byte[] sampleBytes = BitConverter.GetBytes(sample);
            audioBytes[i * 2] = sampleBytes[0];
            audioBytes[i * 2 + 1] = sampleBytes[1];
        }

        using (MemoryStream stream = new MemoryStream())
        {
            int byteRate = clip.frequency * clip.channels * 2;

            WriteString(stream, "RIFF");
            WriteInt(stream, 36 + audioBytes.Length);
            WriteString(stream, "WAVE");
            WriteString(stream, "fmt ");
            WriteInt(stream, 16);
            WriteShort(stream, 1);
            WriteShort(stream, (short)clip.channels);
            WriteInt(stream, clip.frequency);
            WriteInt(stream, byteRate);
            WriteShort(stream, (short)(clip.channels * 2));
            WriteShort(stream, 16);
            WriteString(stream, "data");
            WriteInt(stream, audioBytes.Length);
            stream.Write(audioBytes, 0, audioBytes.Length);

            return stream.ToArray();
        }
    }

    private void ShowStatus(string message)
    {
        string displayMessage = message;
        if (!IsBlank(latestTranscript))
        {
            displayMessage += "\n\nTranscript:\n" + latestTranscript;
        }

        if (statusText != null)
        {
            statusText.text = displayMessage;
        }

        if (statusWhiteboard != null)
        {
            statusWhiteboard.SetResponse(displayMessage);
        }

        if (verboseLogging)
        {
            Debug.Log(message);
        }
    }

    private void ShowTranscript(string transcript)
    {
        latestTranscript = IsBlank(transcript)
            ? ""
            : transcript.Replace("Transcript:\n", "").Trim();

        if (transcriptText != null)
        {
            transcriptText.text = transcript;
        }

        if (statusWhiteboard != null && !IsBlank(transcript))
        {
            statusWhiteboard.SetResponse(transcript);
        }
    }

    private void SetButtons(bool startEnabled, bool stopEnabled)
    {
        if (startRecordButton != null)
        {
            startRecordButton.interactable = startEnabled;
        }

        if (stopRecordButton != null)
        {
            stopRecordButton.interactable = stopEnabled;
        }
    }

    private bool WasControllerTogglePressed()
    {
        return OVRInput.GetDown(controllerToggleButton);
    }

    private bool IsRetryableSpeechToTextError(long responseCode)
    {
        return responseCode == 0 ||
            responseCode == 408 ||
            responseCode == 429 ||
            responseCode == 500 ||
            responseCode == 502 ||
            responseCode == 503 ||
            responseCode == 504;
    }

    private string BuildSpeechToTextFailureMessage(long responseCode, string requestError)
    {
        if (responseCode == 503)
        {
            return "Gemini speech-to-text is temporarily unavailable. Wait a minute and try recording again.\n\nHTTP 503: " + requestError;
        }

        if (responseCode == 429)
        {
            return "Gemini speech-to-text hit a rate limit or quota limit. Wait a bit, then try a shorter recording.\n\nHTTP 429: " + requestError;
        }

        if (responseCode == 401 || responseCode == 403)
        {
            return "Gemini rejected the API key. Check GEMINI_API_KEY in .env.\n\nHTTP " + responseCode + ": " + requestError;
        }

        if (responseCode == 400)
        {
            return "Gemini could not process the audio request. Try a shorter recording or check the model name.\n\nHTTP 400: " + requestError;
        }

        return "Speech-to-text failed. Check your network, API key, and Console.\n\nHTTP " + responseCode + ": " + requestError;
    }

    private string LoadEnvValue(string variableName)
    {
        string envPath = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), ".env");
        if (!File.Exists(envPath))
        {
            return Environment.GetEnvironmentVariable(variableName);
        }

        foreach (string rawLine in File.ReadAllLines(envPath))
        {
            string line = rawLine.Trim();
            if (IsBlank(line) || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }

            if (line.StartsWith("export ", StringComparison.Ordinal))
            {
                line = line.Substring("export ".Length).Trim();
            }

            int separator = line.IndexOf('=');
            if (separator <= 0 || line.Substring(0, separator).Trim() != variableName)
            {
                continue;
            }

            return line.Substring(separator + 1).Trim().Trim('"', '\'');
        }

        return Environment.GetEnvironmentVariable(variableName);
    }

    private string CleanJson(string text)
    {
        if (text == null)
        {
            return "";
        }

        text = text.Trim().Replace("```json", "").Replace("```", "").Trim();

        int firstBrace = text.IndexOf('{');
        int lastBrace = text.LastIndexOf('}');
        return firstBrace >= 0 && lastBrace > firstBrace ? text.Substring(firstBrace, lastBrace - firstBrace + 1) : text;
    }

    private string EscapeJsonString(string value)
    {
        return value == null
            ? ""
            : value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");
    }

    private void WriteString(Stream stream, string value)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(value);
        stream.Write(bytes, 0, bytes.Length);
    }

    private void WriteInt(Stream stream, int value)
    {
        byte[] bytes = BitConverter.GetBytes(value);
        stream.Write(bytes, 0, bytes.Length);
    }

    private void WriteShort(Stream stream, short value)
    {
        byte[] bytes = BitConverter.GetBytes(value);
        stream.Write(bytes, 0, bytes.Length);
    }

    private bool IsBlank(string value)
    {
        return string.IsNullOrEmpty(value) || value.Trim().Length == 0;
    }
}

[Serializable]
public class SpeechGeminiApiResponse
{
    public SpeechGeminiCandidate[] candidates;
}

[Serializable]
public class SpeechGeminiCandidate
{
    public SpeechGeminiContent content;
}

[Serializable]
public class SpeechGeminiContent
{
    public SpeechGeminiPart[] parts;
}

[Serializable]
public class SpeechGeminiPart
{
    public string text;
    public bool thought;
}

[Serializable]
public class SpeechTranscriptResult
{
    public string transcript;
}
