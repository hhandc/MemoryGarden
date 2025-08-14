using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class MicManager : MonoBehaviour
{
    private AudioSource audioSource;
    private string microphoneDevice;

    void Start()
    {
        // 사용 가능한 마이크 장치 확인
        if (Microphone.devices.Length > 0)
        {
            microphoneDevice = Microphone.devices[0]; // 첫 번째 마이크 사용
            Debug.Log("Using microphone: " + microphoneDevice);

            audioSource = GetComponent<AudioSource>();
            audioSource.loop = true;

            // 마이크로부터 오디오 클립 시작 (무한 루프)
            audioSource.clip = Microphone.Start(microphoneDevice, true, 10, 44100);

            // 마이크가 준비될 때까지 대기
            while (Microphone.GetPosition(microphoneDevice) <= 0) { }

            // 재생 시작
            audioSource.Play();
        }
        else
        {
            Debug.LogWarning("No microphone detected!");
        }
    }

    void OnDisable()
    {
        // 마이크 종료
        if (Microphone.IsRecording(microphoneDevice))
        {
            Microphone.End(microphoneDevice);
        }
    }
}
