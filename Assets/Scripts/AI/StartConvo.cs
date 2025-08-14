// using System.Collections;
// using UnityEngine;
// using UnityEngine.UI;
// using TMPro;
// using UnityEngine.Networking;
// using Newtonsoft.Json;
// using System.IO;
// using System.Text;

// public class NPCJournalWriter : MonoBehaviour
// {
//     [Header("UI")]
//     public Button startButton;
//     public Button stopButton;
//     public TextMeshProUGUI npcText;

//     [Header("Journal System")]
//     public JournalBookView journalBook; // Your existing journal display script

//     [Header("OpenAI")]
//     public string openAIApiKey = "YOUR_KEY";
//     public string whisperModel = "whisper-1";

//     private string tempAudioPath;
//     private bool isRecording = false;

//     void Start()
//     {
//         stopButton.gameObject.SetActive(false);
//         startButton.onClick.AddListener(StartConversation);
//         stopButton.onClick.AddListener(StopRecording);
//     }

//     void StartConversation()
//     {
//         npcText.text = "저한테 오늘의 일기를 얘기해주시면, 제가 대신 적어드릴게요!";
//         stopButton.gameObject.SetActive(true);
//         startButton.gameObject.SetActive(false);

//         StartCoroutine(BeginRecording());
//     }

//     IEnumerator BeginRecording()
//     {
//         isRecording = true;
//         tempAudioPath = Path.Combine(Application.persistentDataPath, "journal_entry.wav");
//         // Start microphone recording
//         Microphone.End(null);
//         AudioClip clip = Microphone.Start(null, false, 60, 44100);

//         // Wait until stop
//         while (isRecording) yield return null;

//         // Save audio
//         SavWav.Save(tempAudioPath, clip);

//         // Send to Whisper
//         StartCoroutine(SendToWhisper(tempAudioPath));
//     }

//     void StopRecording()
//     {
//         isRecording = false;
//         stopButton.gameObject.SetActive(false);
//         startButton.gameObject.SetActive(true);
//         npcText.text = "기록 중... 잠시만 기다려주세요.";
//     }

//     IEnumerator SendToWhisper(string audioPath)
//     {
//         byte[] audioBytes = File.ReadAllBytes(audioPath);
//         WWWForm form = new WWWForm();
//         form.AddBinaryData("file", audioBytes, "journal_entry.wav", "audio/wav");
//         form.AddField("model", whisperModel);
//         form.AddField("language", "ko");

//         UnityWebRequest request = UnityWebRequest.Post("https://api.openai.com/v1/audio/transcriptions", form);
//         request.SetRequestHeader("Authorization", "Bearer " + openAIApiKey);

//         yield return request.SendWebRequest();

//         if (request.result == UnityWebRequest.Result.Success)
//         {
//             string transcript = JsonConvert.DeserializeObject<WhisperResponse>(request.downloadHandler.text).text.Trim();
//             npcText.text = "일기를 적었어요! 📖";

//             // Save to journal
//             if (journalBook != null)
//             {
//                 journalBook.AddEntry("오늘의 일기", transcript);
//             }
//         }
//         else
//         {
//             npcText.text = "⚠️ 오류: " + request.error;
//         }
//     }

//     [System.Serializable]
//     public class WhisperResponse
//     {
//         public string text;
//     }
// }
