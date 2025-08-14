using System;

namespace MemoryGarden.AI
{
    [Serializable] public class WhisperResp { public string text; }

    [Serializable] public class ChatMessage { public string role; public string content; }
    [Serializable] public class ChatReq { public string model; public ChatMessage[] messages; }
    [Serializable] public class ChatChoice { public ChatMessage message; }
    [Serializable] public class ChatResp { public ChatChoice[] choices; }
}
