public interface IContextAnalysisService
{
    Task<NameExtractionResult> ExtractNamesAndRolesAsync(string text, IEnumerable<Speaker> existingSpeakers);
    Task<Speaker?> AnalyzeReferenceAsync(string text, IEnumerable<Speaker> speakers);
    Task<string?> DetermineRoleFromContextAsync(string text);
    Task<bool> ContainsNameMentionAsync(string text, string name);
}
