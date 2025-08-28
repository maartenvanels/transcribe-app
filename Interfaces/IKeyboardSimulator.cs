namespace TranscribeApp.Interfaces
{
    public interface IKeyboardSimulator : IDisposable
    {
        void TypeText(string text);
        void BackspaceText(int characterCount);
        bool IsAvailable { get; }
    }
}
