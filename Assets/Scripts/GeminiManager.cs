using System;
using System.Collections;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class GeminiManager : MonoBehaviour
{
    private string apiKey = "";

    [SerializeField] private string model = "gemini-3.5-flash";
    [SerializeField] private string[] fallbackModels = { "gemini-2.5-flash" };

    [Header("Debug")]
    [SerializeField] private bool verboseLogging = false;

    [Header("Reliability")]
    [SerializeField] private int maxFeedbackRetries = 2;
    [SerializeField] private float retryDelaySeconds = 1.5f;
    [SerializeField] private int requestTimeoutSeconds = 45;

    [Header("UI References")]
    [SerializeField] private TMP_InputField answerInput;
    [SerializeField] private TMP_Text outputText;
    [SerializeField] private Button submitButton;
    [SerializeField] private WhiteboardController outputWhiteboard;

    [Header("Optional Avatar Animator")]
    [SerializeField] private Animator avatarAnimator;

    [Header("Interview Question")]
    [TextArea(2, 4)]
    [SerializeField] private string interviewQuestion =
        "Tell me about a time you worked through a team conflict.";

    private string lastSubmittedAnswer = "";
    private Coroutine talkingPulse;
    private Coroutine noddingPulse;
    private bool isProcessingFeedback;

    public bool IsProcessingFeedback => isProcessingFeedback;

    private void Start()
    {
        apiKey = LoadApiKey();

        if (submitButton != null)
        {
            submitButton.onClick.AddListener(OnSubmitClicked);
        }

        ShowOutput(GetReadyMessage());
    }

    private void OnSubmitClicked()
    {
        if (answerInput == null)
        {
            ShowOutput("Missing AnswerInput reference. Drag your TMP_InputField into the Inspector.");
            return;
        }

        StartCoroutine(SendAnswerToGemini(answerInput.text));
    }

    public void SubmitAnswer(string userAnswer)
    {
        StartCoroutine(SendAnswerToGemini(userAnswer));
    }

    public string CurrentInterviewQuestion => interviewQuestion;

    public void SetInterviewQuestion(string question)
    {
        if (IsBlank(question))
        {
            return;
        }

        interviewQuestion = question.Trim();
        ShowOutput(GetReadyMessage());
    }

    public void ShowSampleFeedback(string transcript)
    {
        isProcessingFeedback = false;
        lastSubmittedAnswer = IsBlank(transcript)
            ? "I worked with a teammate who was blocked, clarified the task, split the work, and helped us finish on time."
            : transcript.Trim();

        CoachFeedback feedback = new CoachFeedback
        {
            overallScore = 8,
            strength1 = "Clear team context and collaborative action.",
            strength2 = "Shows communication and initiative.",
            improvement1 = "Add one measurable result.",
            improvement2 = "Name your exact responsibility earlier.",
            starSituation = "Team project had a blocked teammate.",
            starTask = "Keep the group aligned and moving.",
            starAction = "Reached out, clarified work, and divided tasks.",
            starResult = "Team finished, but add a stronger metric.",
            gesture = "encourage",
            followUpQuestion = "What specific outcome proved your approach worked?"
        };

        ShowOutput(FormatFeedback(feedback));
        TriggerAvatarGesture(feedback.gesture);
    }

    public IEnumerator SendAnswerToGemini(string userAnswer)
    {
        isProcessingFeedback = true;

        if (IsBlank(apiKey))
        {
            ShowOutput("Missing Gemini API key. Copy .env.example to .env and add GEMINI_API_KEY.");
            isProcessingFeedback = false;
            yield break;
        }

        if (IsBlank(userAnswer))
        {
            ShowOutput("Enter an interview answer first.");
            isProcessingFeedback = false;
            yield break;
        }

        lastSubmittedAnswer = userAnswer.Trim();
        ShowOutput("Transcript:\n" + lastSubmittedAnswer + "\n\nSending answer to Gemini...");

        string prompt = BuildInterviewCoachPrompt(interviewQuestion, userAnswer);
        string requestJson = BuildRequestJson(prompt);

        string rawResponse = "";
        long responseCode = 0;
        string requestError = "";
        bool requestSucceeded = false;

        foreach (string modelName in BuildFeedbackModelList())
        {
            string url = "https://generativelanguage.googleapis.com/v1beta/models/" + modelName + ":generateContent";

            for (int attempt = 1; attempt <= maxFeedbackRetries + 1; attempt++)
            {
                using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
                {
                    byte[] bodyRaw = Encoding.UTF8.GetBytes(requestJson);

                    request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.timeout = requestTimeoutSeconds;

                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("x-goog-api-key", apiKey);

                    if (verboseLogging)
                    {
                        Debug.Log("Sending Gemini Request JSON:\n" + requestJson);
                    }

                    yield return request.SendWebRequest();

                    rawResponse = request.downloadHandler != null ? request.downloadHandler.text : "";
                    responseCode = request.responseCode;
                    requestError = request.error;

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        model = modelName;
                        requestSucceeded = true;
                        break;
                    }

                    Debug.LogWarning(
                        "Gemini feedback request failed on " + modelName +
                        ". HTTP Code: " + responseCode +
                        ", Unity Error: " + requestError);

                    if (verboseLogging)
                    {
                        Debug.Log("Gemini API Error Response:\n" + rawResponse);
                    }
                }

                if (IsRetryableGeminiError(responseCode) && attempt <= maxFeedbackRetries)
                {
                    ShowOutput("Gemini is busy. Retrying coaching feedback...");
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
            ShowOutput(
                "Gemini coaching is temporarily unavailable.\n\n" +
                "Use Preview for a local sample, or try Record again in a moment.\n\n" +
                "HTTP " + responseCode + ": " + requestError
            );

            isProcessingFeedback = false;
            yield break;
        }

        if (verboseLogging)
        {
            Debug.Log("Raw Gemini API Response:\n" + rawResponse);
        }

        try
        {
            CoachFeedback feedback = ParseGeminiResponse(rawResponse);

            ShowOutput(FormatFeedback(feedback));

            TriggerAvatarGesture(feedback.gesture);
            isProcessingFeedback = false;
        }
        catch (Exception e)
        {
            Debug.LogError("Parsing failed:");
            Debug.LogException(e);

            ShowOutput(
                "Gemini responded, but Unity could not parse the response.\n\n" +
                "Use Preview for a local sample, or try Record again.\n\n" +
                "Error:\n" + e.Message
            );
            isProcessingFeedback = false;
        }
    }

    private string[] BuildFeedbackModelList()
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

    private CoachFeedback ParseGeminiResponse(string rawResponse)
    {
        if (IsBlank(rawResponse))
        {
            throw new Exception("Raw Gemini response is empty.");
        }

        GeminiApiResponse geminiResponse =
            JsonUtility.FromJson<GeminiApiResponse>(rawResponse);

        if (geminiResponse == null)
        {
            throw new Exception("Could not parse the outer Gemini response.");
        }

        if (geminiResponse.candidates == null || geminiResponse.candidates.Length == 0)
        {
            throw new Exception("Gemini returned no candidates.");
        }

        GeminiCandidate firstCandidate = geminiResponse.candidates[0];

        if (firstCandidate.content == null)
        {
            throw new Exception("Gemini candidate content is null.");
        }

        if (firstCandidate.content.parts == null || firstCandidate.content.parts.Length == 0)
        {
            throw new Exception("Gemini candidate has no parts.");
        }

        StringBuilder responseTextBuilder = new StringBuilder();

        foreach (GeminiPart part in firstCandidate.content.parts)
        {
            if (part != null && !IsBlank(part.text))
            {
                responseTextBuilder.Append(part.text);
            }
        }

        string feedbackJson = responseTextBuilder.ToString();

        if (IsBlank(feedbackJson))
        {
            throw new Exception("Gemini text response is empty after combining parts.");
        }

        feedbackJson = CleanJson(feedbackJson);

        if (verboseLogging)
        {
            Debug.Log("Clean Feedback JSON:\n" + feedbackJson);
        }

        if (!feedbackJson.Trim().StartsWith("{") || !feedbackJson.Trim().EndsWith("}"))
        {
            throw new Exception("Feedback JSON is incomplete or invalid. Gemini likely got cut off before finishing.");
        }

        CoachFeedback feedback =
            JsonUtility.FromJson<CoachFeedback>(feedbackJson);

        if (feedback == null)
        {
            throw new Exception("Could not parse CoachFeedback JSON.");
        }

        ApplyFeedbackFallbacks(feedback);

        return feedback;
    }

    private string LoadApiKey()
    {
        return LoadEnvValue("GEMINI_API_KEY");
    }

    private string LoadEnvValue(string variableName)
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string[] envPaths =
        {
            Path.Combine(projectRoot, ".env")
        };

        foreach (string envPath in envPaths)
        {
            if (!File.Exists(envPath))
            {
                continue;
            }

            try
            {
                foreach (string rawLine in File.ReadAllLines(envPath))
                {
                    string line = rawLine.Trim();

                    if (IsBlank(line) || line.StartsWith("#"))
                    {
                        continue;
                    }

                    if (line.StartsWith("export "))
                    {
                        line = line.Substring("export ".Length).Trim();
                    }

                    int equalsIndex = line.IndexOf('=');

                    if (equalsIndex <= 0)
                    {
                        continue;
                    }

                    string key = line.Substring(0, equalsIndex).Trim();

                    if (key != variableName)
                    {
                        continue;
                    }

                    string value = StripEnvQuotes(line.Substring(equalsIndex + 1).Trim());

                    if (IsBlank(value) || value == "paste_your_gemini_api_key_here")
                    {
                        continue;
                    }

                    Debug.Log("Loaded " + variableName + " from " + Path.GetFileName(envPath) + ".");
                    return value;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not read " + Path.GetFileName(envPath) + ": " + e.Message);
            }
        }

        return "";
    }

    private string StripEnvQuotes(string value)
    {
        if (value.Length >= 2)
        {
            char first = value[0];
            char last = value[value.Length - 1];

            if ((first == '"' && last == '"') || (first == '\'' && last == '\''))
            {
                return value.Substring(1, value.Length - 2);
            }
        }

        return value;
    }

    private void ApplyFeedbackFallbacks(CoachFeedback feedback)
    {
        if (IsBlank(feedback.strength1))
        {
            feedback.strength1 = "You gave a relevant answer.";
        }

        if (IsBlank(feedback.strength2))
        {
            feedback.strength2 = "Your answer shows effort and communication.";
        }

        if (IsBlank(feedback.improvement1))
        {
            feedback.improvement1 = "Add more specific details.";
        }

        if (IsBlank(feedback.improvement2))
        {
            feedback.improvement2 = "Include a clearer result or outcome.";
        }

        if (IsBlank(feedback.starSituation))
        {
            feedback.starSituation = "Add more context about the situation.";
        }

        if (IsBlank(feedback.starTask))
        {
            feedback.starTask = "State your responsibility more clearly.";
        }

        if (IsBlank(feedback.starAction))
        {
            feedback.starAction = "Explain the specific actions you took.";
        }

        if (IsBlank(feedback.starResult))
        {
            feedback.starResult = "End with a measurable or specific result.";
        }

        if (IsBlank(feedback.gesture))
        {
            feedback.gesture = "talking";
        }

        if (IsBlank(feedback.followUpQuestion))
        {
            feedback.followUpQuestion = "Can you add one more specific detail to your answer?";
        }
    }

    private string BuildInterviewCoachPrompt(string question, string answer)
    {
        return
            "You are an interview coach inside a VR/MR interview practice app.\n\n" +
            "Analyze the user's interview answer for the STAR method.\n\n" +
            "Return only JSON using the required schema. The result will be shown on a small VR whiteboard, so keep it concise.\n" +
            "Each string field must be one short phrase or sentence, 12 words maximum. Do not use markdown.\n\n" +

            "Allowed gesture values:\n" +
            "talking, nod, think, point, clap, thumbs_up, encourage\n\n" +

            "Gesture rules:\n" +
            "- Use clap or thumbs_up for a strong answer.\n" +
            "- Use encourage for an okay answer that needs improvement.\n" +
            "- Use think for an unclear or incomplete answer.\n" +
            "- Use point when the feedback should direct attention to the STAR feedback board.\n\n" +

            "Interview question:\n" +
            question + "\n\n" +

            "User answer:\n" +
            answer;
    }

    private string BuildRequestJson(string prompt)
    {
        return
            "{\n" +
            "  \"contents\": [\n" +
            "    {\n" +
            "      \"parts\": [\n" +
            "        {\n" +
            "          \"text\": \"" + EscapeJsonString(prompt) + "\"\n" +
            "        }\n" +
            "      ]\n" +
            "    }\n" +
            "  ],\n" +
            "  \"generationConfig\": {\n" +
            "    \"responseMimeType\": \"application/json\",\n" +
            "    \"responseSchema\": {\n" +
            "      \"type\": \"OBJECT\",\n" +
            "      \"properties\": {\n" +
            "        \"overallScore\": { \"type\": \"NUMBER\" },\n" +
            "        \"strength1\": { \"type\": \"STRING\" },\n" +
            "        \"strength2\": { \"type\": \"STRING\" },\n" +
            "        \"improvement1\": { \"type\": \"STRING\" },\n" +
            "        \"improvement2\": { \"type\": \"STRING\" },\n" +
            "        \"starSituation\": { \"type\": \"STRING\" },\n" +
            "        \"starTask\": { \"type\": \"STRING\" },\n" +
            "        \"starAction\": { \"type\": \"STRING\" },\n" +
            "        \"starResult\": { \"type\": \"STRING\" },\n" +
            "        \"gesture\": { \"type\": \"STRING\" },\n" +
            "        \"followUpQuestion\": { \"type\": \"STRING\" }\n" +
            "      },\n" +
            "      \"required\": [\n" +
            "        \"overallScore\",\n" +
            "        \"strength1\",\n" +
            "        \"strength2\",\n" +
            "        \"improvement1\",\n" +
            "        \"improvement2\",\n" +
            "        \"starSituation\",\n" +
            "        \"starTask\",\n" +
            "        \"starAction\",\n" +
            "        \"starResult\",\n" +
            "        \"gesture\",\n" +
            "        \"followUpQuestion\"\n" +
            "      ]\n" +
            "    },\n" +
            "    \"thinkingConfig\": {\n" +
            "      \"thinkingBudget\": 0\n" +
            "    },\n" +
            "    \"temperature\": 0.2,\n" +
            "    \"maxOutputTokens\": 768\n" +
            "  }\n" +
            "}";
    }

    private string EscapeJsonString(string value)
    {
        if (value == null)
        {
            return "";
        }

        return value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\n", "\\n")
            .Replace("\r", "\\r")
            .Replace("\t", "\\t");
    }

    private string CleanJson(string text)
    {
        if (text == null)
        {
            return "";
        }

        text = text.Trim();

        text = text.Replace("```json", "");
        text = text.Replace("```", "");
        text = text.Trim();

        int firstBrace = text.IndexOf('{');
        int lastBrace = text.LastIndexOf('}');

        if (firstBrace >= 0 && lastBrace >= 0 && lastBrace > firstBrace)
        {
            return text.Substring(firstBrace, lastBrace - firstBrace + 1);
        }

        return text;
    }

    private string FormatFeedback(CoachFeedback feedback)
    {
        const int transcriptLimit = 140;
        const int bulletLimit = 70;
        const int starLimit = 75;
        const int followUpLimit = 100;

        string transcriptSection = IsBlank(lastSubmittedAnswer)
            ? ""
            : "Transcript\n" + Shorten(lastSubmittedAnswer, transcriptLimit) + "\n\n";

        return
            "Coach Feedback\n\n" +
            transcriptSection +
            "Score  " + feedback.overallScore.ToString("0.#") + "/10\n\n" +

            "Good:\n" +
            "- " + Shorten(feedback.strength1, bulletLimit) + "\n" +
            "- " + Shorten(feedback.strength2, bulletLimit) + "\n\n" +

            "Improve:\n" +
            "- " + Shorten(feedback.improvement1, bulletLimit) + "\n" +
            "- " + Shorten(feedback.improvement2, bulletLimit) + "\n\n" +

            "STAR:\n" +
            "S: " + Shorten(feedback.starSituation, starLimit) + "\n" +
            "T: " + Shorten(feedback.starTask, starLimit) + "\n" +
            "A: " + Shorten(feedback.starAction, starLimit) + "\n" +
            "R: " + Shorten(feedback.starResult, starLimit) + "\n\n" +

            "Next Step:\n" + Shorten(feedback.followUpQuestion, followUpLimit);
    }

    private void TriggerAvatarGesture(string gesture)
    {
        if (avatarAnimator == null)
        {
            Debug.Log("No avatar animator assigned. Gesture would be: " + gesture);
            return;
        }

        switch (gesture)
        {
            case "talking":
                PulseAnimatorBool("talking", 2f, ref talkingPulse);
                break;

            case "nod":
                PulseAnimatorBool("nodding", 1.25f, ref noddingPulse);
                break;

            case "think":
                PulseAnimatorBool("talking", 1.25f, ref talkingPulse);
                break;

            case "point":
                PulseAnimatorBool("nodding", 1.25f, ref noddingPulse);
                break;

            case "clap":
                PulseAnimatorBool("nodding", 1.25f, ref noddingPulse);
                break;

            case "thumbs_up":
                PulseAnimatorBool("nodding", 1.25f, ref noddingPulse);
                break;

            case "encourage":
                PulseAnimatorBool("talking", 1.5f, ref talkingPulse);
                PulseAnimatorBool("nodding", 1.25f, ref noddingPulse);
                break;

            default:
                Debug.LogWarning("Unknown gesture from Gemini: " + gesture + ". Falling back to talking.");
                PulseAnimatorBool("talking", 1.5f, ref talkingPulse);
                break;
        }
    }

    private void PulseAnimatorBool(string parameterName, float duration, ref Coroutine activePulse)
    {
        if (!HasAnimatorParameter(parameterName))
        {
            if (verboseLogging)
            {
                Debug.LogWarning("Animator is missing parameter: " + parameterName);
            }

            return;
        }

        if (activePulse != null)
        {
            StopCoroutine(activePulse);
        }

        activePulse = StartCoroutine(PulseAnimatorBoolRoutine(parameterName, duration));
    }

    private IEnumerator PulseAnimatorBoolRoutine(string parameterName, float duration)
    {
        avatarAnimator.SetBool(parameterName, true);
        yield return new WaitForSeconds(duration);
        avatarAnimator.SetBool(parameterName, false);
    }

    private bool HasAnimatorParameter(string parameterName)
    {
        foreach (AnimatorControllerParameter parameter in avatarAnimator.parameters)
        {
            if (parameter.name == parameterName)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsRetryableGeminiError(long responseCode)
    {
        return responseCode == 0 ||
            responseCode == 408 ||
            responseCode == 429 ||
            responseCode == 500 ||
            responseCode == 502 ||
            responseCode == 503 ||
            responseCode == 504;
    }

    private void ShowOutput(string message)
    {
        if (outputWhiteboard != null)
        {
            outputWhiteboard.SetResponse(message);
        }

        if (outputText != null)
        {
            outputText.text = message;
        }

        if (verboseLogging)
        {
            Debug.Log(message);
        }
    }

    private string GetReadyMessage()
    {
        return
            "Interview Coach\n\nQuestion:\n" +
            interviewQuestion +
            "\n\nRecord your answer aloud.";
    }

    private bool IsBlank(string value)
    {
        return string.IsNullOrEmpty(value) || value.Trim().Length == 0;
    }

    private string Shorten(string value, int maxCharacters)
    {
        if (IsBlank(value) || value.Length <= maxCharacters)
        {
            return value;
        }

        return value.Substring(0, Mathf.Max(0, maxCharacters - 3)).TrimEnd() + "...";
    }
}

[Serializable]
public class GeminiApiResponse
{
    public GeminiCandidate[] candidates;
}

[Serializable]
public class GeminiCandidate
{
    public GeminiContent content;
    public string finishReason;
}

[Serializable]
public class GeminiContent
{
    public GeminiPart[] parts;
    public string role;
}

[Serializable]
public class GeminiPart
{
    public string text;
    public bool thought;
    public string thoughtSignature;
}

[Serializable]
public class CoachFeedback
{
    public float overallScore;

    public string strength1;
    public string strength2;

    public string improvement1;
    public string improvement2;

    public string starSituation;
    public string starTask;
    public string starAction;
    public string starResult;

    public string gesture;
    public string followUpQuestion;
}
