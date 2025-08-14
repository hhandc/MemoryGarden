using UnityEngine;
using System.Collections;
using System.IO;

public class VoiceInputManager : MonoBehaviour
{
    public int maxRecordingTime = 5; // seconds
    private AudioClip recordedClip;
    private string micName;

    public void StartRecording()
    {
        if (Microphone.devices.Length == 0)
        {
            Debug.LogError("No microphone detected.");
            return;
        }

        micName = Microphone.devices[0];
        recordedClip = Microphone.Start(micName, false, maxRecordingTime, 44100);
        Debug.Log("🎙️ Recording...");
        StartCoroutine(StopRecordingAfterDelay(maxRecordingTime));
    }

    IEnumerator StopRecordingAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        Microphone.End(micName);
        Debug.Log("🎙️ Finished recording.");

        string path = Application.dataPath + "/recorded.wav";
        SaveWav(recordedClip, path);
        FindObjectOfType<ChatManager>().ProcessRecordedAudio(path);
    }

    void SaveWav(AudioClip clip, string path)
    {
        var wavData = WavUtility.FromAudioClip(clip);
        File.WriteAllBytes(path, wavData);
    }
}
