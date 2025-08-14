using UnityEngine;

public class NPCOptionHandler : MonoBehaviour
{
    public JournalUI journalUI;

    public void OnDiaryClicked()   // 일기
    {
        if (journalUI) journalUI.ToggleBook();
    }

    public void OnAskClicked()     // 물어보기
    {
        Debug.Log("Chat/Ask flow starts here…");
        // trigger your ChatGPT/voice pipeline
    }
}