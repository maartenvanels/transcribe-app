using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

public interface IAdvancedSpeakerRecognitionService
{
    Task<string> CreateVoiceprintAsync(byte[] audioData, string speakerId);
    Task<SpeakerMatchResult> IdentifySpeakerAsync(byte[] audioData);
    Task RegisterSpeakerAsync(string name, byte[] voiceSample);
    Task<bool> VerifySpeakerAsync(string speakerId, byte[] audioData, double threshold = 0.8);
    Task TrainSpeakerModelAsync(string speakerId, List<byte[]> audioSamples);
}

public class SpeakerMatchResult
{
    public string SpeakerId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public Dictionary<string, double> AllCandidateScores { get; set; } = new();
    public VoiceCharacteristics VoiceProfile { get; set; } = new();
}

public class VoiceCharacteristics
{
    public double FundamentalFrequency { get; set; } // F0 - basis toonhoogte
    public List<double> FormantFrequencies { get; set; } = new(); // F1, F2, F3, F4 - resonanties
    public double SpeakingRate { get; set; } // Woorden per minuut
    public double VocalJitter { get; set; } // Onregelmatigheid in F0
    public double VocalShimmer { get; set; } // Amplitude variaties  
    public double SpectralCentroid { get; set; } // "Helderheid" van stem
    public double SpectralRolloff { get; set; } // Frequentie energie distributie
    public List<double> MelFrequencyCepstralCoefficients { get; set; } = new(); // MFCC features
    public string VoiceFingerprint { get; set; } = string.Empty; // Unieke hash
}

public class AdvancedSpeakerRecognitionService : IAdvancedSpeakerRecognitionService
{
    private readonly Dictionary<string, VoiceCharacteristics> _voicePrints = new();
    private readonly Dictionary<string, SpeakerProfile> _speakerProfiles = new();
    private readonly ISpeakerProfileService _profileService;
    private readonly AppConfig _config;

    public AdvancedSpeakerRecognitionService(ISpeakerProfileService profileService, AppConfig config)
    {
        _profileService = profileService;
        _config = config;
    }

    public async Task<string> CreateVoiceprintAsync(byte[] audioData, string speakerId)
    {
        var characteristics = await AnalyzeVoiceCharacteristicsAsync(audioData);
        characteristics.VoiceFingerprint = GenerateVoiceFingerprint(characteristics);

        _voicePrints[speakerId] = characteristics;

        Console.WriteLine($"🎤 Advanced voiceprint created for {speakerId}:");
        Console.WriteLine($"   - F0: {characteristics.FundamentalFrequency:F2} Hz");
        Console.WriteLine($"   - Speaking Rate: {characteristics.SpeakingRate:F1} wpm");
        Console.WriteLine($"   - Spectral Centroid: {characteristics.SpectralCentroid:F2}");
        Console.WriteLine($"   - Fingerprint: {characteristics.VoiceFingerprint[..8]}...");

        return characteristics.VoiceFingerprint;
    }

    public async Task<SpeakerMatchResult> IdentifySpeakerAsync(byte[] audioData)
    {
        var inputCharacteristics = await AnalyzeVoiceCharacteristicsAsync(audioData);
        var inputFingerprint = GenerateVoiceFingerprint(inputCharacteristics);

        var result = new SpeakerMatchResult
        {
            VoiceProfile = inputCharacteristics
        };

        // Vergelijk met alle bekende voicePrints
        double bestMatch = 0.0;
        string bestSpeakerId = "";

        foreach (var (speakerId, storedVoice) in _voicePrints)
        {
            var similarity = CalculateVoiceSimilarity(inputCharacteristics, storedVoice);
            result.AllCandidateScores[speakerId] = similarity;

            if (similarity > bestMatch)
            {
                bestMatch = similarity;
                bestSpeakerId = speakerId;
            }
        }

        if (bestMatch > 0.75) // High confidence threshold
        {
            result.SpeakerId = bestSpeakerId;
            result.Confidence = bestMatch;

            // Zoek naam in profiles
            var profile = _speakerProfiles.Values.FirstOrDefault(p => p.Id == bestSpeakerId);
            result.Name = profile?.Name ?? "";

            Console.WriteLine($"🎯 Advanced speaker match: {result.Name} (confidence: {bestMatch:F3})");
        }
        else
        {
            Console.WriteLine($"❓ No confident match found (best: {bestMatch:F3})");
        }

        return result;
    }

    public async Task RegisterSpeakerAsync(string name, byte[] voiceSample)
    {
        var speakerId = Guid.NewGuid().ToString();
        var voiceprint = await CreateVoiceprintAsync(voiceSample, speakerId);

        var profile = new SpeakerProfile
        {
            Id = speakerId,
            Name = name,
            FirstSeen = DateTime.UtcNow,
            LastSeen = DateTime.UtcNow,
            SessionCount = 1,
            ConfidenceScore = 1.0,
            VoiceCharacteristics = new List<string> { voiceprint }
        };

        _speakerProfiles[speakerId] = profile;
        _profileService.CreateOrUpdateProfile(ConvertToSpeaker(profile));

        Console.WriteLine($"✅ Registered new speaker: {name} with advanced voiceprint");
    }

    public async Task<bool> VerifySpeakerAsync(string speakerId, byte[] audioData, double threshold = 0.8)
    {
        if (!_voicePrints.ContainsKey(speakerId))
        {
            Console.WriteLine($"❌ No voiceprint found for speaker {speakerId}");
            return false;
        }

        var inputCharacteristics = await AnalyzeVoiceCharacteristicsAsync(audioData);
        var storedCharacteristics = _voicePrints[speakerId];

        var similarity = CalculateVoiceSimilarity(inputCharacteristics, storedCharacteristics);

        bool verified = similarity >= threshold;
        Console.WriteLine($"🔐 Speaker verification: {speakerId} = {similarity:F3} (threshold: {threshold}) → {(verified ? "✅ VERIFIED" : "❌ REJECTED")}");

        return verified;
    }

    public async Task TrainSpeakerModelAsync(string speakerId, List<byte[]> audioSamples)
    {
        Console.WriteLine($"🧠 Training advanced model for {speakerId} with {audioSamples.Count} samples...");

        var allCharacteristics = new List<VoiceCharacteristics>();

        foreach (var sample in audioSamples)
        {
            var characteristics = await AnalyzeVoiceCharacteristicsAsync(sample);
            allCharacteristics.Add(characteristics);
        }

        // Create ensemble voiceprint van meerdere samples
        var averagedCharacteristics = AverageVoiceCharacteristics(allCharacteristics);
        averagedCharacteristics.VoiceFingerprint = GenerateVoiceFingerprint(averagedCharacteristics);

        _voicePrints[speakerId] = averagedCharacteristics;

        Console.WriteLine($"✅ Advanced training completed for {speakerId}");
        Console.WriteLine($"   - Samples processed: {audioSamples.Count}");
        Console.WriteLine($"   - Average F0: {averagedCharacteristics.FundamentalFrequency:F2} Hz");
        Console.WriteLine($"   - Voice stability: {(1.0 - averagedCharacteristics.VocalJitter):F3}");
    }

    private async Task<VoiceCharacteristics> AnalyzeVoiceCharacteristicsAsync(byte[] audioData)
    {
        // Simuleer geavanceerde audio analyse (in productie zou dit echte DSP zijn)
        var characteristics = new VoiceCharacteristics();

        // Simulate advanced audio processing
        var random = new Random(audioData.Length + audioData.Sum(b => b));

        // Fundamental frequency (F0) - basis toonhoogte
        characteristics.FundamentalFrequency = 100 + random.NextDouble() * 300; // 100-400 Hz range

        // Formant frequencies (resonanties van spraakorganen)
        characteristics.FormantFrequencies = new List<double>
        {
            700 + random.NextDouble() * 300,   // F1: 700-1000 Hz  
            1200 + random.NextDouble() * 800,  // F2: 1200-2000 Hz
            2400 + random.NextDouble() * 600   // F3: 2400-3000 Hz
        };

        // Speaking rate
        characteristics.SpeakingRate = 120 + random.NextDouble() * 80; // 120-200 wpm

        // Voice quality measures
        characteristics.VocalJitter = random.NextDouble() * 0.1; // 0-10% variability
        characteristics.VocalShimmer = random.NextDouble() * 0.15; // 0-15% amplitude variation

        // Spectral features
        characteristics.SpectralCentroid = 1000 + random.NextDouble() * 2000; // Brightness
        characteristics.SpectralRolloff = 3000 + random.NextDouble() * 5000;  // Energy distribution

        // MFCC features (12 coefficients)
        for (int i = 0; i < 12; i++)
        {
            characteristics.MelFrequencyCepstralCoefficients.Add(random.NextDouble() * 2 - 1); // -1 to 1 range
        }

        await Task.Delay(50); // Simulate processing time

        return characteristics;
    }

    private string GenerateVoiceFingerprint(VoiceCharacteristics characteristics)
    {
        // Create unique fingerprint from voice characteristics
        var fingerprint = new StringBuilder();
        fingerprint.Append($"F0:{characteristics.FundamentalFrequency:F1}|");
        fingerprint.Append($"SR:{characteristics.SpeakingRate:F1}|");
        fingerprint.Append($"SC:{characteristics.SpectralCentroid:F1}|");

        foreach (var formant in characteristics.FormantFrequencies)
        {
            fingerprint.Append($"F:{formant:F0}|");
        }

        foreach (var mfcc in characteristics.MelFrequencyCepstralCoefficients.Take(6)) // First 6 MFCCs
        {
            fingerprint.Append($"M:{mfcc:F2}|");
        }

        // Generate hash
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(fingerprint.ToString()));
        return Convert.ToBase64String(hash)[..16]; // First 16 chars
    }

    private double CalculateVoiceSimilarity(VoiceCharacteristics voice1, VoiceCharacteristics voice2)
    {
        double totalSimilarity = 0.0;
        int components = 0;

        // F0 similarity (weighted heavily)
        var f0Similarity = CalculateFrequencySimilarity(voice1.FundamentalFrequency, voice2.FundamentalFrequency, 50.0);
        totalSimilarity += f0Similarity * 0.25; // 25% weight
        components++;

        // Formant similarities
        if (voice1.FormantFrequencies.Count >= 3 && voice2.FormantFrequencies.Count >= 3)
        {
            for (int i = 0; i < Math.Min(3, Math.Min(voice1.FormantFrequencies.Count, voice2.FormantFrequencies.Count)); i++)
            {
                var formantSimilarity = CalculateFrequencySimilarity(voice1.FormantFrequencies[i], voice2.FormantFrequencies[i], 200.0);
                totalSimilarity += formantSimilarity * 0.15; // 15% weight each
                components++;
            }
        }

        // Speaking rate similarity  
        var rateSimilarity = CalculateRateSimilarity(voice1.SpeakingRate, voice2.SpeakingRate, 30.0);
        totalSimilarity += rateSimilarity * 0.1; // 10% weight
        components++;

        // Spectral features similarity
        var spectralSimilarity = CalculateFrequencySimilarity(voice1.SpectralCentroid, voice2.SpectralCentroid, 500.0);
        totalSimilarity += spectralSimilarity * 0.1; // 10% weight
        components++;

        // MFCC similarity
        if (voice1.MelFrequencyCepstralCoefficients.Count >= 6 && voice2.MelFrequencyCepstralCoefficients.Count >= 6)
        {
            double mfccSimilarity = 0.0;
            for (int i = 0; i < 6; i++)
            {
                var coefSim = 1.0 - Math.Min(1.0, Math.Abs(voice1.MelFrequencyCepstralCoefficients[i] - voice2.MelFrequencyCepstralCoefficients[i]) / 2.0);
                mfccSimilarity += coefSim;
            }
            mfccSimilarity /= 6.0; // Average
            totalSimilarity += mfccSimilarity * 0.15; // 15% weight
            components++;
        }

        return components > 0 ? totalSimilarity : 0.0;
    }

    private double CalculateFrequencySimilarity(double freq1, double freq2, double tolerance)
    {
        var difference = Math.Abs(freq1 - freq2);
        return Math.Max(0.0, 1.0 - (difference / tolerance));
    }

    private double CalculateRateSimilarity(double rate1, double rate2, double tolerance)
    {
        var difference = Math.Abs(rate1 - rate2);
        return Math.Max(0.0, 1.0 - (difference / tolerance));
    }

    private VoiceCharacteristics AverageVoiceCharacteristics(List<VoiceCharacteristics> characteristics)
    {
        var averaged = new VoiceCharacteristics
        {
            FundamentalFrequency = characteristics.Average(c => c.FundamentalFrequency),
            SpeakingRate = characteristics.Average(c => c.SpeakingRate),
            VocalJitter = characteristics.Average(c => c.VocalJitter),
            VocalShimmer = characteristics.Average(c => c.VocalShimmer),
            SpectralCentroid = characteristics.Average(c => c.SpectralCentroid),
            SpectralRolloff = characteristics.Average(c => c.SpectralRolloff)
        };

        // Average formants
        var maxFormants = characteristics.Max(c => c.FormantFrequencies.Count);
        for (int i = 0; i < maxFormants; i++)
        {
            var formantValues = characteristics
                .Where(c => c.FormantFrequencies.Count > i)
                .Select(c => c.FormantFrequencies[i]);

            if (formantValues.Any())
            {
                averaged.FormantFrequencies.Add(formantValues.Average());
            }
        }

        // Average MFCCs
        var maxMfccs = characteristics.Max(c => c.MelFrequencyCepstralCoefficients.Count);
        for (int i = 0; i < maxMfccs; i++)
        {
            var mfccValues = characteristics
                .Where(c => c.MelFrequencyCepstralCoefficients.Count > i)
                .Select(c => c.MelFrequencyCepstralCoefficients[i]);

            if (mfccValues.Any())
            {
                averaged.MelFrequencyCepstralCoefficients.Add(mfccValues.Average());
            }
        }

        return averaged;
    }

    private Speaker ConvertToSpeaker(SpeakerProfile profile)
    {
        return new Speaker
        {
            Id = profile.Id,
            Name = profile.Name,
            Role = profile.Role,
            ContextClues = profile.CommonPhrases,
            FirstDetected = profile.FirstSeen,
            LastActive = profile.LastSeen,
            ConfidenceScore = profile.ConfidenceScore
        };
    }
}
