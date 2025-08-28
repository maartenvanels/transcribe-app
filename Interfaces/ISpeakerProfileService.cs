public interface ISpeakerProfileService
{
    Task LoadProfilesAsync();
    Task SaveProfilesAsync();
    void SetUserProfile(string userName, string? userRole = null);
    SpeakerProfile? GetUserProfile();
    SpeakerProfile? FindMatchingProfile(Speaker speaker);
    void UpdateProfile(SpeakerProfile profile, Speaker speaker);
    void CreateOrUpdateProfile(Speaker speaker);
    IEnumerable<SpeakerProfile> GetAllProfiles();
}
