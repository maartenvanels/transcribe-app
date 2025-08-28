namespace TranscribeApp.Interfaces
{
    public interface ITextCorrector : IDisposable
    {
        event EventHandler<string>? CorrectedTextAvailable;

        Task CorrectTextAsync(string text);
        bool IsProcessing { get; }
    }
}
