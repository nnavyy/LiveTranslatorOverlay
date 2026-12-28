using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.IO;
using LiveTranslatorOverlay;
using LiveTranslatorOverlay.Core;
using LiveTranslatorOverlay.Core.Localization;
using LiveTranslatorOverlay.Core.Translation;
using LiveTranslatorOverlay.Core.Feedback;
using LiveTranslatorOverlay.Core.Auth;
using LiveTranslatorOverlay.Core.Profiles;
using LiveTranslatorOverlay.Core.Security;
using System.Text;
using NAudio.CoreAudioApi;
using NAudio.Wave;

const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
AppContext.SetData("LiveTranslatorOverlay.QuotaCacheDirectory", Path.Combine(Path.GetTempPath(), "TranslatorAuditQuota-" + Guid.NewGuid().ToString("N")));
int passed = 0, total = 0;
void Check(string name, bool valid, string evidence)
{
    total++;
    if (valid) passed++;
    Console.WriteLine($"{(valid ? "PASS" : "FAIL")}: {name}: {evidence}");
}
void Set(object obj, string field, object value) => obj.GetType().GetField(field, Fields)!.SetValue(obj, value);
T Get<T>(object obj, string field) => (T)obj.GetType().GetField(field, Fields)!.GetValue(obj)!;
void Mock(object provider, HttpMessageHandler handler)
{
    Get<HttpClient>(provider, "_httpClient").Dispose();
    Set(provider, "_httpClient", new HttpClient(handler));
}

const string directions = "Go north -> turn east -> stop.";
string cleaned = HallucinationDetector.CleanTranslationOutput(directions, directions);
Check("Translation cleanup preserves meaningful arrows", cleaned == directions, cleaned);

var provider = new GroqTranslateProvider("dummy-audit-key");
provider.SetModel("llama-3.3-70b-versatile");
Set(provider, "_cachedInput", "hello"); Set(provider, "_cachedTarget", "id");
Set(provider, "_cachedSource", "en"); Set(provider, "_cachedResult", "Old model output");
var modelHandler = new JsonHandler("{\"choices\":[{\"message\":{\"content\":\"New model output\"}}]}");
Mock(provider, modelHandler);
provider.SetModel("openai/gpt-oss-20b");
string modelOutput = await provider.TranslateAsync("hello", "id", "en");
Check("Changing model invalidates old translation", modelOutput == "New model output" && modelHandler.Calls == 1, $"output={modelOutput}; calls={modelHandler.Calls}");

var capture = new AudioCaptureService();
Set(capture, "_captureFormat", WaveFormat.CreateCustomFormat(WaveFormatEncoding.Pcm, 16000, 1, 64000, 4, 32));
var consume = (CaptureData)Delegate.CreateDelegate(typeof(CaptureData), capture, typeof(AudioCaptureService).GetMethod("OnDataAvailable", Fields)!);
consume([0, 0, 0, 64, 0, 0, 0, 64], (AudioClientBufferFlags)0, 0, 0);
float[] samples = Get<ConcurrentQueue<float>>(capture, "_audioBuffer").ToArray();
Check("PCM32 input preserves sample amplitude", samples.Length == 2 && samples.All(s => Math.Abs(s - 0.5f) < 0.001), string.Join(",", samples));

var fallback = typeof(GroqTranslateProvider).GetField("SharedGoogleFallback", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
Mock(fallback, new JsonHandler("{\"sentences\":[{\"trans\":\"Complete fallback translation\"}]}"));
var truncated = new GroqTranslateProvider("dummy-audit-key");
truncated.SetModel("llama-3.3-70b-versatile");
Mock(truncated, new JsonHandler("data: {\"choices\":[{\"delta\":{\"content\":\"Partial\"},\"finish_reason\":\"length\"}]}\n\ndata: [DONE]\n"));
string streamed = "";
await truncated.TranslateStreamAsync("Complete source sentence", "id", "en", s => streamed = s);
Check("Truncated streams are not cached as complete", Get<string>(truncated, "_cachedInput") != "Complete source sentence" && streamed == "Complete fallback translation", $"result={streamed}; cached={Get<string>(truncated, "_cachedInput")}");

bool listenersReleased = false;
Exception? historyError = null;
var historyThread = new Thread(() =>
{
    var locale = LocalizationManager.Instance;
    var subscriptions = typeof(LocalizationManager).GetField("LanguageChanged", Fields)!;
    object? original = subscriptions.GetValue(locale);
    try
    {
        int before = (original as Delegate)?.GetInvocationList().Length ?? 0;
        var window = new HistoryWindow();
        window.Close();
        int after = (subscriptions.GetValue(locale) as Delegate)?.GetInvocationList().Length ?? 0;
        listenersReleased = before == after;
    }
    catch (Exception ex) { historyError = ex; }
    finally { subscriptions.SetValue(locale, original); }
});
historyThread.SetApartmentState(ApartmentState.STA);
historyThread.Start();
historyThread.Join();
Check("Closed history window releases locale subscription", listenersReleased && historyError == null, historyError?.Message ?? $"released={listenersReleased}");

var queued = new AudioCaptureService();
int active = 0, peak = 0;
async Task Handle(float[] chunk)
{
    int now = Interlocked.Increment(ref active);
    int old;
    do { old = Volatile.Read(ref peak); } while (now > old && Interlocked.CompareExchange(ref peak, now, old) != old);
    await Task.Delay(1500);
    Interlocked.Decrement(ref active);
}
var asyncHandler = typeof(AudioCaptureService).GetProperty("AudioChunkHandler");
if (asyncHandler != null) asyncHandler.SetValue(queued, (Func<float[], Task>)Handle);
else queued.AudioChunkReady += async (_, chunk) => await Handle(chunk);
Set(queued, "_isCapturing", true);
var queue = Get<ConcurrentQueue<float>>(queued, "_audioBuffer");
var loop = (Task)typeof(AudioCaptureService).GetMethod("ChunkEmitterLoop", Fields)!.Invoke(queued, null)!;
for (int n = 0; n < 4; n++)
{
    for (int i = 0; i < 192000; i++) queue.Enqueue((float)(0.1 * Math.Sin(i * 0.1)));
    await Task.Delay(180);
}
queued.Stop();
await loop.WaitAsync(TimeSpan.FromSeconds(3));
await Task.Delay(1600);
Check("Async chunk processing respects two-slot limit", peak > 0 && peak <= 2, $"peak concurrent handlers={peak}");

string dataRoot = Path.Combine(Path.GetTempPath(), "TranslatorAuditData-" + Guid.NewGuid().ToString("N"));
AppContext.SetData("LiveTranslatorOverlay.DataDirectory", dataRoot);
Parallel.For(0, 20, i => FeedbackHistoryManager.AddRecord("Bug", $"Synthetic {i}", "Offline test; never sent", ""));
var reports = FeedbackHistoryManager.Load();
FeedbackHistoryManager.SetDeliveryState(reports[0].Id, "Failed");
FeedbackHistoryManager.SetDeliveryState(reports[1].Id, "Sent");
var persisted = FeedbackHistoryManager.Load();
Check("Concurrent feedback records and delivery state persist separately", persisted.Count == 20
    && persisted.Select(r => r.Id).Distinct().Count() == 20
    && persisted.Any(r => r.DeliveryState == "Failed" && r.Status == "Pending")
    && persisted.Any(r => r.DeliveryState == "Sent" && r.Status == "Pending"), $"records={persisted.Count}; distinct delivery/resolution states");
new AppSettings { UiLanguage = "es" }.Save();
Check("Settings use stable per-user storage", AppSettings.GetSettingsPath() == Path.Combine(dataRoot, "appsettings.json")
    && AppSettings.Load().UiLanguage == "es", "isolated settings round-trip");
var sessionHistory = new TranslationHistory();
for (int i = 0; i < 501; i++) sessionHistory.Add($"phrase-{i}:", "translated");
bool boundedHistory = !sessionHistory.ToString().Contains("phrase-0:") && sessionHistory.ToString().Contains("phrase-500:");
sessionHistory.Clear();
Check("Session history is bounded and clearable", boundedHistory && sessionHistory.ToString() == "", "last 500 entries retained, then cleared");

// StreamingAgreement Local Agreement-2 word and CJK-grapheme stabilization
var agreement = new StreamingAgreement();
var step1 = agreement.Observe("Testing.");
var step2 = agreement.Observe("Testing one two");
var step3 = agreement.Observe("Testing one two three");
var finalStep = agreement.FinalizeSegment("Testing one two three.");
Check("Local Agreement-2 stabilizes English words progressively without premature periods",
    step1.CommittedText == "" && step1.ProvisionalText == "Testing."
    && step2.CommittedText == "Testing" && step2.ProvisionalText == "one two"
    && step3.CommittedText == "Testing one two" && step3.ProvisionalText == "three"
    && finalStep.CommittedText == "Testing one two three.",
    $"step2='{step2.CommittedText}|{step2.ProvisionalText}'; final='{finalStep.CommittedText}'");

agreement.Reset();
var cjk1 = agreement.Observe("今日は");
var cjk2 = agreement.Observe("今日はいい天気です");
var cjkFinal = agreement.FinalizeSegment("今日はいい天気です");
Check("Local Agreement-2 stabilizes CJK characters without inserting spaces",
    cjk2.CommittedText == "今日は" && cjkFinal.CommittedText == "今日はいい天気です",
    $"cjk2='{cjk2.CommittedText}+{cjk2.ProvisionalText}'; final='{cjkFinal.CommittedText}'");

// Hardware-adaptive model tier resolution
Check("Auto model tier selects LargeTurbo when GPU is available and Base on CPU",
    SpeechModelDownload.ResolveEffectiveTier(LocalSpeechModelTier.Auto, gpuAvailable: true) == LocalSpeechModelTier.LargeTurbo
    && SpeechModelDownload.ResolveEffectiveTier(LocalSpeechModelTier.Auto, gpuAvailable: false) == LocalSpeechModelTier.Base
    && SpeechModelDownload.ResolveEffectiveTier(LocalSpeechModelTier.Small, gpuAvailable: true) == LocalSpeechModelTier.Small,
    "auto tiering verified");

// Project domain, salted HWID fingerprint, ECDSA P-256 entitlements & login-optional policy
Check("ProjectDomainConfig defaults cleanly to livetranslator.app addresses",
    ProjectDomainConfig.DefaultDomain == "livetranslator.app"
    && ProjectDomainConfig.NoReplyAddress == "noreply@livetranslator.app"
    && ProjectDomainConfig.SupportAddress == "support@livetranslator.app",
    $"domain={ProjectDomainConfig.Domain}; noreply={ProjectDomainConfig.NoReplyAddress}");

object? prevHwSeed = AppContext.GetData("LiveTranslatorOverlay.HardwareSeed");
string acctRoot = Path.Combine(Path.GetTempPath(), "TranslatorAccountAudit-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(acctRoot);
try
{
    AppContext.SetData("LiveTranslatorOverlay.HardwareSeed", "audit-device-seed-A");
    var hwA1 = LiveTranslatorOverlay.Core.Security.HardwareFingerprint.GetCurrent(acctRoot);
    var hwA2 = LiveTranslatorOverlay.Core.Security.HardwareFingerprint.GetCurrent(acctRoot);
    AppContext.SetData("LiveTranslatorOverlay.HardwareSeed", "audit-device-seed-B");
    var hwB = LiveTranslatorOverlay.Core.Security.HardwareFingerprint.GetCurrent(acctRoot);
    Check("Salted HardwareFingerprint produces deterministic 64-hex SHA-256 and User#XXXXX tag",
        hwA1.FingerprintHash.Length == 64 && hwA1.FingerprintHash == hwA2.FingerprintHash
        && hwA1.GuestDisplayTag.StartsWith("User#", StringComparison.Ordinal) && hwA1.GuestDisplayTag.Length == 10
        && hwA1.FingerprintHash != hwB.FingerprintHash,
        $"tagA={hwA1.GuestDisplayTag}; tagB={hwB.GuestDisplayTag}");

    var (pubPem, privPem) = LiveTranslatorOverlay.Core.Security.EntitlementSignature.GenerateKeyPairPem();
    var now = DateTimeOffset.UtcNow;
    var signed = LiveTranslatorOverlay.Core.Security.EntitlementSignature.SignEntitlement(
        "donor@example.test", "insider", 10000, true, hwA1.FingerprintHash, now, now.AddDays(30), privPem);
    var tampered = signed with { ActiveTier = "supporter" };
    Check("ECDSA P-256 signed entitlement verifies device binding and rejects tampering, wrong HWID, and expiry",
        LiveTranslatorOverlay.Core.Security.EntitlementSignature.VerifyEntitlement(signed, pubPem, hwA1.FingerprintHash, now)
        && !LiveTranslatorOverlay.Core.Security.EntitlementSignature.VerifyEntitlement(signed, pubPem, hwB.FingerprintHash, now)
        && !LiveTranslatorOverlay.Core.Security.EntitlementSignature.VerifyEntitlement(signed, pubPem, hwA1.FingerprintHash, now.AddDays(31))
        && !LiveTranslatorOverlay.Core.Security.EntitlementSignature.VerifyEntitlement(tampered, pubPem, hwA1.FingerprintHash, now),
        "p256 verified");

    AppContext.SetData("LiveTranslatorOverlay.HardwareSeed", "audit-device-seed-A");
    var communityClient = new CommunityClient(acctRoot);
    var guestSupporterBlocked = await communityClient.SubmitSupportChoiceAsync("supporter", 0, "", CancellationToken.None);
    var guestInsiderBlocked = await communityClient.SubmitSupportChoiceAsync("insider", 0, "", CancellationToken.None);
    var guestDonateOk = await communityClient.SubmitSupportChoiceAsync("donation", 500, "Guest support", CancellationToken.None);
    var guestLedger = communityClient.GetGuestDonations();
    Check("License badges require login while Donate works without login as User#XXXXX",
        !guestSupporterBlocked.Success && guestSupporterBlocked.Message.Contains("Login required", StringComparison.OrdinalIgnoreCase)
        && !guestInsiderBlocked.Success && guestInsiderBlocked.Message.Contains("Login required", StringComparison.OrdinalIgnoreCase)
        && guestDonateOk.Success && guestDonateOk.Message.Contains(hwA1.GuestDisplayTag, StringComparison.Ordinal)
        && guestLedger != null && guestLedger.TotalDonatedCents == 500 && guestLedger.GuestTag == hwA1.GuestDisplayTag,
        $"guestTag={guestLedger?.GuestTag}; guestCents={guestLedger?.TotalDonatedCents}");

    var otpRes = await communityClient.SendLoginOtpAsync("donor@example.test", CancellationToken.None);
    var loginRes = await communityClient.VerifyLoginOtpAsync("donor@example.test", "123456", CancellationToken.None);
    var donateRes = await communityClient.SubmitSupportChoiceAsync("donation", 1500, "Indonesian pack", CancellationToken.None);
    var insiderRes = await communityClient.SubmitSupportChoiceAsync("insider", 0, "Beta tester", CancellationToken.None);
    var reloaded = AccountSessionStore.Load(acctRoot);
    Check("Account login, custom donation, and $100 Insider beta unlock persist with solo-dev message & HWID",
        otpRes.Success && loginRes.Success && donateRes.Success && insiderRes.Success
        && donateRes.Message.Contains("solo developer", StringComparison.OrdinalIgnoreCase)
        && reloaded != null && reloaded.TotalDonatedCents == 11500
        && reloaded.BetaAccessUnlocked && reloaded.ActiveTier == "insider"
        && reloaded.HardwareFingerprintHash == hwA1.FingerprintHash
        && reloaded.History.Length == 2,
        $"tier={reloaded?.ActiveTier}; total={reloaded?.TotalDonatedCents}; history={reloaded?.History.Length}");

    string onlineRoot = Path.Combine(acctRoot, "online-beta-gate");
    Directory.CreateDirectory(onlineRoot);
    File.WriteAllText(Path.Combine(onlineRoot, "community.json"), """{"url":"https://example.supabase.co/","publishableKey":"sb_publishable_testkey","previewManualRequests":true}""");
    using var mockHttp = new HttpClient(new GatedBetaMockHandler());
    var gatedClient = new CommunityClient(onlineRoot, mockHttp);
    var signedOutBeta = await gatedClient.FetchGatedBetaManifestAsync("win-x64", CancellationToken.None);
    var freeLogin = await gatedClient.VerifyLoginOtpAsync("free@example.test", "123456", CancellationToken.None);
    var freeBeta = await gatedClient.FetchGatedBetaManifestAsync("win-x64", CancellationToken.None);
    var insiderLogin = await gatedClient.VerifyLoginOtpAsync("insider@example.test", "123456", CancellationToken.None);
    var insiderBeta = await gatedClient.FetchGatedBetaManifestAsync("win-x64", CancellationToken.None);
    var parsedBeta = insiderBeta.Allowed && insiderBeta.ManifestJson != null
        ? LiveTranslatorOverlay.Core.Update.StableRelease.Read(insiderBeta.ManifestJson, "win-x64", "beta")
        : null;
    Check("Private beta feed denies signed-out and free users and serves signed manifest to verified Insider",
        !signedOutBeta.Allowed && freeLogin.Success && !freeBeta.Allowed
        && insiderLogin.Success && insiderBeta.Allowed && parsedBeta != null && parsedBeta.Version == new Version(1, 1, 2),
        $"freeAllowed={freeBeta.Allowed}; insiderAllowed={insiderBeta.Allowed}; betaVer={parsedBeta?.Version}");

    var localProfile = new UserProfileState("AkungTester", true, true, true, false, DateTimeOffset.UtcNow);
    UserProfileStore.Save(acctRoot, localProfile);
    var reloadedProfile = UserProfileStore.Load(acctRoot);
    var previewAll = communityClient.BuildLocalPreviewPage(CommunityBoard.AllTime, TimeSpan.FromMinutes(12));
    var previewSupporters = communityClient.BuildLocalPreviewPage(CommunityBoard.Supporters, TimeSpan.Zero, "AkungTester");
    UserProfileStore.Clear(acctRoot);
    var clearedProfile = UserProfileStore.Load(acctRoot);
    Check("User profile store and local preview rankings work offline across All and Supporters boards",
        reloadedProfile != null && reloadedProfile.Nickname == "AkungTester" && reloadedProfile.SyncUsage
        && previewAll.Available && previewAll.Entries is [{ Nickname: "AkungTester", Score: 720 }]
        && previewSupporters.Available && previewSupporters.Entries is [{ Nickname: "AkungTester", SupportCents: 12000 }]
        && clearedProfile == null,
        $"allScore={previewAll.Entries.FirstOrDefault()?.Score}; supCents={previewSupporters.Entries.FirstOrDefault()?.SupportCents}");

    OwnerAdminConfigStore.Save(acctRoot, new OwnerAdminConfig("https://example.supabase.co/", "service_role_test"));
    var ownerCfg = OwnerAdminConfigStore.Load(acctRoot);
    OwnerAdminConfigStore.Clear(acctRoot);
    var clearedOwnerCfg = OwnerAdminConfigStore.Load(acctRoot);
    Check("Owner admin config store persists and clears encrypted Supabase credentials",
        ownerCfg != null && ownerCfg.SupabaseUrl == "https://example.supabase.co/" && ownerCfg.ServiceRoleKey == "service_role_test"
        && clearedOwnerCfg == null,
        $"loadedUrl={ownerCfg?.SupabaseUrl}; cleared={clearedOwnerCfg == null}");

    var silentTrimmed = LocalSpeechService.TrimToSpeechSpan(new float[32000], Array.Empty<Whisper.net.VadSegmentData>());
    var voicedBuffer = new float[96000];
    for (int i = 8000; i < 24000; i++) voicedBuffer[i] = 0.25f;
    for (int i = 56000; i < 72000; i++) voicedBuffer[i] = 0.35f;
    var trimmedSpans = LocalSpeechService.TrimToSpeechSpan(
        voicedBuffer,
        [
            new Whisper.net.VadSegmentData(TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(1.5)),
            new Whisper.net.VadSegmentData(TimeSpan.FromSeconds(3.5), TimeSpan.FromSeconds(4.5))
        ]);
    Check("LocalSpeechService trims pure silence and collapses long internal dead gaps while padding speech onsets",
        silentTrimmed.Length == 0 && trimmedSpans.Length == 48000 && trimmedSpans.Any(s => s > 0.2f),
        $"silentLen={silentTrimmed.Length}; trimmedLen={trimmedSpans.Length}");

    var sentenceAudio = new AudioCaptureService
    {
        EnableStreamingWindows = true,
        EmitInterimWindows = false,
        SentenceMinSpeechMs = 400,
        StreamingSilenceCommitMs = 300
    };
    var sentenceQueue = Get<ConcurrentQueue<float>>(sentenceAudio, "_audioBuffer");
    int interimCount = 0;
    int finalCount = 0;
    using var sentenceDone = new SemaphoreSlim(0);
    sentenceAudio.StreamingWindowHandler = (_, isFinal) =>
    {
        if (isFinal)
        {
            Interlocked.Increment(ref finalCount);
            sentenceDone.Release();
        }
        else
        {
            Interlocked.Increment(ref interimCount);
        }
        return Task.CompletedTask;
    };
    Set(sentenceAudio, "_isCapturing", true);
    for (int i = 0; i < 8000; i++) sentenceQueue.Enqueue((float)(0.1 * Math.Sin(i * 0.1)));
    for (int i = 0; i < 8000; i++) sentenceQueue.Enqueue(0f);
    var sentenceLoop = (Task)typeof(AudioCaptureService).GetMethod("ChunkEmitterLoop", Fields)!.Invoke(sentenceAudio, null)!;
    bool gotFinalSentence = await sentenceDone.WaitAsync(TimeSpan.FromSeconds(5));
    await Task.Delay(150);
    sentenceAudio.Stop();
    await sentenceLoop.WaitAsync(TimeSpan.FromSeconds(2));
    Check("AudioCaptureService sentence mode suppresses interim updates and emits one finalized sentence on pause",
        gotFinalSentence && interimCount == 0 && finalCount == 1,
        $"interim={interimCount}; final={finalCount}");

    var valleySignal = new float[16000 * 3];
    for (int i = 0; i < valleySignal.Length; i++) valleySignal[i] = 0.25f;
    for (int i = 36000; i < 38000; i++) valleySignal[i] = 0.0005f;
    int splitSample = AudioCaptureService.FindLowestEnergySplitSample(valleySignal, 32000, 1280);

    var nonstopAudio = new AudioCaptureService
    {
        EnableStreamingWindows = true,
        EmitInterimWindows = false,
        SentenceMinSpeechMs = 600,
        ContinuousClauseMs = 2000,
        StreamingMaxWindowMs = 2800
    };
    var nonstopQueue = Get<ConcurrentQueue<float>>(nonstopAudio, "_audioBuffer");
    int nonstopInterim = 0;
    int nonstopFinal = 0;
    using var nonstopSecondClause = new SemaphoreSlim(0);
    nonstopAudio.StreamingWindowHandler = (_, isFinal) =>
    {
        if (isFinal)
        {
            if (Interlocked.Increment(ref nonstopFinal) == 2)
                nonstopSecondClause.Release();
        }
        else
        {
            Interlocked.Increment(ref nonstopInterim);
        }
        return Task.CompletedTask;
    };
    Set(nonstopAudio, "_isCapturing", true);
    for (int i = 0; i < 16000 * 6; i++)
        nonstopQueue.Enqueue((float)(0.12 * Math.Sin(i * 0.09)));
    var nonstopLoop = (Task)typeof(AudioCaptureService).GetMethod("ChunkEmitterLoop", Fields)!.Invoke(nonstopAudio, null)!;
    bool gotTwoNonstopClauses = await nonstopSecondClause.WaitAsync(TimeSpan.FromSeconds(5));
    nonstopAudio.Stop();
    await nonstopLoop.WaitAsync(TimeSpan.FromSeconds(4));
    Check("AudioCaptureService splits unbroken nonstop speech at low-energy valleys without waiting for silence",
        splitSample >= 36000 && splitSample <= 38000 && gotTwoNonstopClauses && nonstopInterim == 0 && nonstopFinal >= 2,
        $"valleyIdx={splitSample}; interim={nonstopInterim}; final={nonstopFinal}");

    string dedupEn = SentenceBoundaryDeduplicator.StripOverlapPrefix(
        "However, due to the slow communication channels, styles in the West",
        "in the West could lag behind by 25 years.");
    string dedupId = SentenceBoundaryDeduplicator.StripOverlapPrefix(
        "Tim-tim virtual memiliki standar keunggulan yang sama",
        "keunggulan yang sama dengan tim konvensional.");
    string dedupRu = SentenceBoundaryDeduplicator.StripOverlapPrefix(
        "были приняты взгляды Аристотеля и его школы",
        "его школы в различных местах Рима");
    string dedupJa = SentenceBoundaryDeduplicator.StripOverlapPrefix(
        "インターネットで敵対的環境コースについて検索すると",
        "検索すると、おそらく現地企業の住所が出てくるでしょう。");
    string preserveShortWord = SentenceBoundaryDeduplicator.StripOverlapPrefix(
        "I think that",
        "that we should continue");
    Check("SentenceBoundaryDeduplicator removes multi-script clause boundary overlaps while preserving short words",
        dedupEn == "could lag behind by 25 years."
        && dedupId == "dengan tim konvensional."
        && dedupRu == "в различных местах Рима"
        && dedupJa == "おそらく現地企業の住所が出てくるでしょう。"
        && preserveShortWord == "that we should continue",
        $"en='{dedupEn}'; ja='{dedupJa}'; short='{preserveShortWord}'");
}
finally
{
    AppContext.SetData("LiveTranslatorOverlay.HardwareSeed", prevHwSeed);
    if (Directory.Exists(acctRoot)) Directory.Delete(acctRoot, recursive: true);
}

// Profile management, legacy migration, and Google Auth PKCE checks (isolated temp directory).
string profileRoot = Path.Combine(Path.GetTempPath(), "TranslatorProfileAudit-" + Guid.NewGuid().ToString("N"));
try
{
    Directory.CreateDirectory(profileRoot);
    AppContext.SetData("LiveTranslatorOverlay.DataDirectory", profileRoot);
    new AppSettings
    {
        DeviceId = "ID-KEEP-ME01",
        SourceLangTag = "ja",
        TargetLangTag = "en",
        FontSizeIndex = 2,
        HideFromCapture = true
    }.Save();

    var pm = ProfileManager.Instance;
    typeof(ProfileManager).GetMethod("ResetCacheForTests", Fields)!.Invoke(pm, null);
    var starter = pm.GetAllProfiles();
    var initial = pm.GetActiveProfile();
    var settingsBeforeProfile = AppSettings.Load();
    Check("Public profile store seeds default modular profile without mutating AppSettings or DeviceId",
        starter.Count == 1 && initial.Id == "default" && initial.AvatarKind == "illustrated"
        && typeof(UserProfile).GetProperty("CaptionOpacity") == null
        && settingsBeforeProfile.SourceLangTag == "ja" && settingsBeforeProfile.TargetLangTag == "en"
        && settingsBeforeProfile.DeviceId == "ID-KEEP-ME01",
        $"count={starter.Count}; active={initial.Id}; kind={initial.AvatarKind}; device={settingsBeforeProfile.DeviceId}");

    var customComp = AvatarComposition.Randomize(new Random(42));
    string spec = customComp.ToCompactSpec();
    bool specParsed = AvatarComposition.TryParseSpec(spec, out var parsedComp);
    bool legacySpecParsed = AvatarComposition.TryParseSpec("grid|#1E293B|ring|#0A84FF|cat|#F4F4F8|hoodie|#2563EB|shades|headphones|spark", out var legacyComp);
    var custom = pm.CreateFromTemplate("default", "Valorant Night", ownerAccountId: "google-sub-1", activate: true);
    custom.Bio = "JP / EN stream translator";
    custom.LanguageTag = "JP / EN";
    custom.Avatar = parsedComp;
    custom.AccentColorHex = "not-a-color"; // Invalid -> fallback
    var savedCustom = pm.SaveProfile(custom, activate: true);
    var settingsAfterSwitch = AppSettings.Load();
    Check("Modular avatar builder normalizes parts, round-trips spec, and stays decoupled from AppSettings",
        specParsed && parsedComp.CharacterId == customComp.CharacterId
        && legacySpecParsed && legacyComp.CharacterId == "cat" && legacyComp.BannerStyle == "cybergrid"
        && pm.GetActiveProfile().Id == savedCustom.Id
        && savedCustom.Name == "Valorant Night"
        && savedCustom.Bio == "JP / EN stream translator"
        && savedCustom.AccentColorHex == savedCustom.Avatar.AccentColorHex
        && settingsAfterSwitch.SourceLangTag == "ja"
        && settingsAfterSwitch.EngineIndex == settingsBeforeProfile.EngineIndex
        && settingsAfterSwitch.SttModeIndex == settingsBeforeProfile.SttModeIndex
        && settingsAfterSwitch.FontSizeIndex == 2
        && settingsAfterSwitch.HideFromCapture
        && settingsAfterSwitch.DeviceId == "ID-KEEP-ME01",
        $"id={savedCustom.Id}; char={savedCustom.Avatar.CharacterId}; decoupledDevice={settingsAfterSwitch.DeviceId}");

    string exportedJson = pm.ExportProfileJson(savedCustom.Id);
    var imported = pm.ImportProfileJson(exportedJson, ownerAccountId: "", activate: false);
    Check("Profile JSON export strips account ID and re-imports cleanly",
        !exportedJson.Contains("google-sub-1") && imported.Id != savedCustom.Id && imported.Name == "Valorant Night",
        $"importedId={imported.Id}");

    // Deleting down to last profile must be blocked
    foreach (var p in pm.GetAllProfiles().Skip(1).ToList())
        pm.DeleteProfile(p.Id);
    bool lastDeleted = pm.DeleteProfile(pm.GetAllProfiles()[0].Id);
    Check("Profile manager prevents deleting the final remaining profile",
        !lastDeleted && pm.GetAllProfiles().Count == 1,
        $"remaining={pm.GetAllProfiles().Count}");

    // Google OAuth PKCE S256 & client_secret_*.json parsing + DPAPI protection
    const string rfcVerifier = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
    string rfcChallenge = GoogleAuthService.ComputeCodeChallenge(rfcVerifier);
    Check("PKCE S256 challenge matches RFC 7636 test vector",
        rfcChallenge == "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM",
        rfcChallenge);

    string googleConsoleJson = "{\"installed\":{\"client_id\":\"123-abc.apps.googleusercontent.com\",\"client_secret\":\"sec-xyz\"}}";
    var parsedCfg = GoogleOAuthConfig.ParseJson(googleConsoleJson);
    GoogleOAuthConfig.SaveUserConfig(parsedCfg.ClientId, parsedCfg.ClientSecret);
    string rawCfgText = File.ReadAllText(GoogleOAuthConfig.GetUserConfigPath());
    var loadedCfg = GoogleOAuthConfig.Load();
    Check("Google Desktop OAuth config parses console JSON and protects secret with DPAPI",
        loadedCfg.ClientId == "123-abc.apps.googleusercontent.com" && loadedCfg.ClientSecret == "sec-xyz" && !rawCfgText.Contains("sec-xyz"),
        $"clientId={loadedCfg.ClientId}; plaintextSecretAbsent={!rawCfgText.Contains("sec-xyz")}");

    var oauthHandler = new OAuthMockHandler();
    var authSvc = new GoogleAuthService(new HttpClient(oauthHandler))
    {
        TokenEndpoint = "https://oauth.local/token",
        UserInfoEndpoint = "https://oauth.local/userinfo",
        RevokeEndpoint = "https://oauth.local/revoke"
    };
    string authUri = authSvc.BuildAuthorizationUri(loadedCfg.ClientId, "http://127.0.0.1:5000/callback/", rfcChallenge, "state-xyz");
    var mismatchEx = false;
    try
    {
        var badQuery = System.Web.HttpUtility.ParseQueryString("code=abc&state=wrong");
        GoogleAuthService.ValidateCallback(badQuery, "state-xyz");
    }
    catch (InvalidOperationException) { mismatchEx = true; }

    var completeMethod = typeof(GoogleAuthService).GetMethod("CompleteCodeExchangeAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
    var session = await (Task<GoogleAccountSession>)completeMethod.Invoke(authSvc, [loadedCfg, "auth-code-1", "http://127.0.0.1:5000/callback/", rfcVerifier, CancellationToken.None])!;
    string sessionFileText = File.ReadAllText(GoogleAccountSession.GetSessionPath());
    var googleProfile = pm.EnsureGoogleAccountProfile(session);
    var reloadedSession = GoogleAccountSession.Load();
    await authSvc.SignOutAsync();
    Check("Google OAuth token exchange, encrypted session persistence, profile binding, and sign-out work end-to-end",
        authUri.Contains("code_challenge_method=S256") && mismatchEx
        && session.Email == "alex@gmail.com" && !sessionFileText.Contains("tok-access-secret")
        && reloadedSession?.AccessToken == "tok-access-secret"
        && googleProfile.OwnerAccountId == "google-user-99" && googleProfile.Name == "Alex Rivera"
        && !File.Exists(GoogleAccountSession.GetSessionPath()) && authSvc.CurrentSession == null,
        $"profile={googleProfile.Name}; encrypted={!sessionFileText.Contains("tok-access-secret")}");

    var publicClient = GoogleOAuthConfig.FromPublicId("123-publisher.apps.googleusercontent.com");
    var returning = await (Task<GoogleAccountSession>)completeMethod.Invoke(authSvc, [publicClient, "auth-code-2",
        "http://127.0.0.1:5000/callback/", rfcVerifier, CancellationToken.None])!;
    var reopened = pm.EnsureGoogleAccountProfile(returning);
    await authSvc.SignOutAsync();
    var sent = System.Web.HttpUtility.ParseQueryString(oauthHandler.LastTokenForm);
    Check("A mock provider accepting a public ID and PKCE reopens the existing local profile",
        sent["client_id"] == publicClient.ClientId && sent["code_verifier"] == rfcVerifier &&
        sent["client_secret"] == null && sent["code"] == "auth-code-2" && reopened.Id == googleProfile.Id,
        "simulated second sign-in");

    oauthHandler.RequireDesktopSecret = true;
    bool rejected = false;
    try
    {
        await (Task<GoogleAccountSession>)completeMethod.Invoke(authSvc, [publicClient, "mock-code",
            "http://127.0.0.1:5000/callback/", rfcVerifier, CancellationToken.None])!;
    }
    catch (GoogleClientConfigurationException) { rejected = true; }
    Check("Missing Desktop secret reports a client configuration failure without creating a session",
        rejected && authSvc.CurrentSession == null && !File.Exists(GoogleAccountSession.GetSessionPath()),
        "simulated invalid_request");
    await (Task<GoogleAccountSession>)completeMethod.Invoke(authSvc, [loadedCfg, "mock-code-2",
        "http://127.0.0.1:5000/callback/", rfcVerifier, CancellationToken.None])!;
    sent = System.Web.HttpUtility.ParseQueryString(oauthHandler.LastTokenForm);
    Check("Saved Desktop credential accompanies PKCE only in the token request",
        sent["client_secret"] == loadedCfg.ClientSecret && sent["code_verifier"] == rfcVerifier &&
        !authUri.Contains("client_secret") && !authUri.Contains(loadedCfg.ClientSecret),
        "simulated configured sign-in");
    await authSvc.SignOutAsync();

    // Ranking, per-profile usage tracking, HWID fingerprint, and RPC segment submission checks
    var nowUtc = DateTimeOffset.UtcNow;
    var prevMonthUtc = new DateTimeOffset(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(-10);
    string expectedMonth = nowUtc.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

    string defaultId = pm.GetAllProfiles()[0].Id;
    pm.RecordAudioUsage(defaultId, TimeSpan.FromSeconds(45), prevMonthUtc);
    pm.RecordAudioUsage(googleProfile.Id, TimeSpan.FromSeconds(30), nowUtc);
    var balAfter = pm.RecordAudioUsage(defaultId, TimeSpan.FromSeconds(15), nowUtc.AddMinutes(1));
    Check("Per-profile audio usage rolls monthly UTC counters and keeps all-time totals",
        balAfter != null && balAfter.TotalAudioSeconds == 60 && balAfter.MonthlyAudioSeconds == 15 && balAfter.UsageMonthUtc == expectedMonth,
        $"total={balAfter?.TotalAudioSeconds}, month={balAfter?.MonthlyAudioSeconds}, monthKey={balAfter?.UsageMonthUtc}");

    var googleForRank = new GoogleAccountSession
    {
        UserId = "google-rank-1",
        Email = "rank@gmail.com",
        DisplayName = "RankPlayer",
        SignedInUtc = DateTime.UtcNow
    };
    googleForRank.Save();
    var rankDir = Path.Combine(profileRoot, "rank-rpc");
    Directory.CreateDirectory(rankDir);
    File.WriteAllText(Path.Combine(rankDir, "profiles.json"), File.ReadAllText(ProfileManager.GetProfilesPath()));
    File.WriteAllText(Path.Combine(rankDir, "google-account.json"), File.ReadAllText(GoogleAccountSession.GetSessionPath()));

    var hw1 = HardwareFingerprint.GetCurrent(rankDir);
    var hw2 = HardwareFingerprint.GetCurrent(rankDir);
    var localClient = new CommunityClient(rankDir);
    var allBoard = localClient.BuildLocalPreviewPage(CommunityBoard.AllTime, TimeSpan.FromSeconds(10), "");
    var monthBoard = localClient.BuildLocalPreviewPage(CommunityBoard.ThisMonth, TimeSpan.FromSeconds(10), "");
    var googleSaveResult = await localClient.SaveProfileAsync("RankPlayerPro", true, true, false, false, CancellationToken.None);
    Check("Local multi-profile rankings, HWID determinism, and Google ranking profile save work offline",
        hw1.FingerprintHash.Length == 64 && hw1.FingerprintHash == hw2.FingerprintHash
        && allBoard.Available && allBoard.Entries.Length >= 2 && allBoard.Entries[0].Score == 60 && allBoard.Entries[1].Score == 30
        && monthBoard.Available && monthBoard.Entries.Length >= 2 && monthBoard.Entries[0].Score == 30 && monthBoard.Entries[1].Score == 15
        && googleSaveResult.Success && localClient.GetCachedProfile()?.Nickname == "RankPlayerPro",
        $"allTop={allBoard.Entries.FirstOrDefault()?.Nickname}:{allBoard.Entries.FirstOrDefault()?.Score}, monthTop={monthBoard.Entries.FirstOrDefault()?.Nickname}:{monthBoard.Entries.FirstOrDefault()?.Score}");

    File.WriteAllText(Path.Combine(rankDir, "community.json"),
        "{\"url\":\"https://rank.local\",\"publishableKey\":\"sb_publishable_testkey\",\"previewManualRequests\":true}");
    AccountSessionStore.Save(rankDir, new AccountSessionState(
        "rank@gmail.com", "RankPlayer", "tok-live-jwt", "free", 0, false, false, DateTimeOffset.UtcNow, [], hw1.FingerprintHash));
    var rpcHandler = new UsageRpcMockHandler();
    var onlineClient = new CommunityClient(rankDir, new HttpClient(rpcHandler));
    var segStart = new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    bool validUpload = await onlineClient.SubmitUsageSegmentAsync(Guid.NewGuid(), segStart, segStart.AddSeconds(15), CancellationToken.None);
    bool tooLongUpload = await onlineClient.SubmitUsageSegmentAsync(Guid.NewGuid(), segStart, segStart.AddSeconds(25), CancellationToken.None);
    Check("Usage segment RPC submits valid <=20s intervals with HWID and rejects >20s gaps",
        validUpload && !tooLongUpload && rpcHandler.Calls == 1 && rpcHandler.LastPath == "/rest/v1/rpc/lt_submit_usage_segment"
        && rpcHandler.LastBearer == "tok-live-jwt" && rpcHandler.LastBody.Contains(hw1.FingerprintHash),
        $"calls={rpcHandler.Calls}, path={rpcHandler.LastPath}, valid={validUpload}, tooLong={tooLongUpload}");

    // Anti-AFK GuestAudioUsage checks with deterministic controllable clock
    var afkDir = Path.Combine(profileRoot, "afk-clock");
    var fakeTime = new TestTimeProvider(new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero));
    var afkClock = new GuestAudioUsage(afkDir, fakeTime, TimeSpan.FromSeconds(30));
    afkClock.Start();
    fakeTime.Advance(TimeSpan.FromSeconds(15));
    var idleTick1 = afkClock.CheckpointWithInterval();
    fakeTime.Advance(TimeSpan.FromSeconds(15));
    var idleTick2 = afkClock.CheckpointWithInterval();
    bool idleBlocked = idleTick1.Added == TimeSpan.Zero && idleTick2.Added == TimeSpan.Zero && afkClock.IsIdleAfk;
    Check("Anti-AFK clock awards zero time while app is left idle without translations",
        idleBlocked && idleTick2.Total == TimeSpan.Zero,
        $"tick1={idleTick1.Added.TotalSeconds}s, tick2={idleTick2.Added.TotalSeconds}s, idle={afkClock.IsIdleAfk}");

    bool rejectedErr = afkClock.RecordTranslationActivity("hello", "[Failed to translate] hello");
    bool accepted1 = afkClock.RecordTranslationActivity("hello world", "halo dunia");
    fakeTime.Advance(TimeSpan.FromSeconds(15));
    var activeTick = afkClock.CheckpointWithInterval();
    fakeTime.Advance(TimeSpan.FromSeconds(19)); // Total since activity = 34s -> 15s remaining in 30s lease
    var tailTick = afkClock.CheckpointWithInterval();
    fakeTime.Advance(TimeSpan.FromSeconds(15)); // Still idle -> 0s added
    var expiredTick = afkClock.CheckpointWithInterval();
    bool wentIdleAfterExpiry = afkClock.IsIdleAfk;

    bool dup1 = afkClock.RecordTranslationActivity("  Same  Text ", "Terjemahan Sama");
    bool dup2 = afkClock.RecordTranslationActivity("same text", "terjemahan sama");
    bool dup3Blocked = afkClock.RecordTranslationActivity("same text", "terjemahan sama");
    Check("Anti-AFK clock credits active translation leases, trims tail after 30s, and blocks spam loops",
        !rejectedErr && accepted1 && activeTick.Added == TimeSpan.FromSeconds(15)
        && tailTick.Added == TimeSpan.FromSeconds(15) && expiredTick.Added == TimeSpan.Zero
        && wentIdleAfterExpiry && dup1 && dup2 && !dup3Blocked && expiredTick.Total == TimeSpan.FromSeconds(30),
        $"active={activeTick.Added.TotalSeconds}s, tail={tailTick.Added.TotalSeconds}s, wentIdle={wentIdleAfterExpiry}, total={expiredTick.Total.TotalSeconds}s, dup3={!dup3Blocked}");

    // Badge system coverage: Donor ($3), Supporter ($19.99), Insider ($100), Active (1h+), Dedicated (10h+), Veteran (50h+), Legend (200h+), Top Translator (#1)
    string[] smallDonor = CommunityBadge.ResolveIds("free", 300, true, 0, false);
    string[] supporter20 = CommunityBadge.ResolveIds("supporter", 1999, false, 3_600, false);
    string[] insider100 = CommunityBadge.ResolveIds("insider", 12000, true, 720_000, true);
    bool usageTiersOk =
        CommunityBadge.ForActiveSeconds(3_599) == null &&
        CommunityBadge.ForActiveSeconds(3_600)?.Id == "Active Translator" &&
        CommunityBadge.ForActiveSeconds(36_000)?.Id == "Dedicated" &&
        CommunityBadge.ForActiveSeconds(180_000)?.Id == "Veteran" &&
        CommunityBadge.ForActiveSeconds(720_000)?.Id == "Legend";
    Check("Donor, license tier, active milestone, and #1 Top Translator badges resolve accurately",
        smallDonor.SequenceEqual(["Donor"])
        && supporter20.SequenceEqual(["Supporter", "Active Translator"])
        && insider100.SequenceEqual(["Insider", "Donor", "Top Translator", "Legend"])
        && usageTiersOk,
        $"donor=[{string.Join(",", smallDonor)}], sup20=[{string.Join(",", supporter20)}], ins100=[{string.Join(",", insider100)}]");

    // WPF STA window instantiation checks for all updated/new windows
    bool allWindowsClean = false;
    Exception? wpfError = null;
    var uiThread = new Thread(() =>
    {
        try
        {
            var locale = LocalizationManager.Instance;
            var subscriptions = typeof(LocalizationManager).GetField("LanguageChanged", Fields)!;
            int before = (subscriptions.GetValue(locale) as Delegate)?.GetInvocationList().Length ?? 0;

            var studio = new ProfileStudioWindow();
            studio.Close();
            var googleWin = new GoogleAccountWindow();
            googleWin.Close();
            var fbWin = new FeedbackWindow();
            fbWin.Close();
            var communityWin = new CommunityWindow(null!, TimeSpan.FromMinutes(12), showSupport: false);
            communityWin.Close();
            var ownerWin = new OwnerGrantsWindow(null!);
            ownerWin.Close();
            var devWin = new DeveloperWindow(null!);
            devWin.Close();

            int after = (subscriptions.GetValue(locale) as Delegate)?.GetInvocationList().Length ?? 0;
            allWindowsClean = before == after;
        }
        catch (Exception ex) { wpfError = ex; }
    });
    uiThread.SetApartmentState(ApartmentState.STA);
    uiThread.Start();
    uiThread.Join();
    Check("New and restyled WPF windows instantiate and release locale subscriptions cleanly",
        allWindowsClean && wpfError == null,
        wpfError?.ToString() ?? $"listenersBalanced={allWindowsClean}");
}
finally
{
    AppContext.SetData("LiveTranslatorOverlay.DataDirectory", null);
    typeof(ProfileManager).GetMethod("ResetCacheForTests", Fields)!.Invoke(ProfileManager.Instance, null);
    try { Directory.Delete(profileRoot, true); } catch { }
}


Console.WriteLine($"Audit checks: {passed}/{total} passed");
Environment.ExitCode = passed == total ? 0 : 1;

delegate void CaptureData(ReadOnlySpan<byte> bytes, AudioClientBufferFlags flags, long position, long clock);
sealed class JsonHandler(string body) : HttpMessageHandler
{
    public int Calls { get; private set; }
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Calls++;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
    }
}

sealed class GatedBetaMockHandler : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        string path = request.RequestUri?.AbsolutePath ?? "";
        string reqBody = request.Content != null ? await request.Content.ReadAsStringAsync(token) : "";
        if (path.EndsWith("/auth/v1/verify", StringComparison.Ordinal))
        {
            string tok = reqBody.Contains("insider@example.test", StringComparison.Ordinal) ? "tok-insider" : "tok-free";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($$"""{"access_token":"{{tok}}"}""") };
        }
        string auth = request.Headers.Authorization?.Parameter ?? "";
        if (path.EndsWith("/rest/v1/rpc/lt_my_account_summary", StringComparison.Ordinal))
        {
            if (auth == "tok-insider")
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"email":"insider@example.test","activeTier":"insider","verifiedTotalCents":10000,"betaAccessUnlocked":true,"history":[]}""") };
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"email":"free@example.test","activeTier":"free","verifiedTotalCents":0,"betaAccessUnlocked":false,"history":[]}""") };
        }
        if (path.EndsWith("/functions/v1/beta-release", StringComparison.Ordinal))
        {
            if (auth != "tok-insider")
                return new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("""{"error":"Beta access denied."}""") };
            string manifestJson = ("""
                {"line":"ml","channel":"beta","version":"1.1.2","packages":{
                  "win-x64":{"url":"https://example.supabase.co/storage/v1/object/sign/beta-releases/v1.1.2/win-x64/LiveTranslatorOverlay-Windows-x64.zip?token=abc","size":4096,"sha256":"__HASH__"}
                }}
                """).Replace("__HASH__", new string('A', 64));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(manifestJson) };
        }
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}

sealed class OAuthMockHandler : HttpMessageHandler
{
    public string LastTokenForm { get; private set; } = "";
    public bool RequireDesktopSecret { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        string url = request.RequestUri?.ToString() ?? "";
        if (url.Contains("/token"))
        {
            LastTokenForm = await request.Content!.ReadAsStringAsync(token);
            if (RequireDesktopSecret && !LastTokenForm.Contains("client_secret="))
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent("""{"error":"invalid_request","error_description":"client_secret is missing."}""")
                };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"access_token\":\"tok-access-secret\",\"refresh_token\":\"tok-refresh-secret\",\"expires_in\":3600}")
            };
        }
        if (url.Contains("/userinfo"))
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"sub\":\"google-user-99\",\"email\":\"alex@gmail.com\",\"name\":\"Alex Rivera\",\"given_name\":\"Alex\",\"email_verified\":true}")
            };
        }
        return new HttpResponseMessage(HttpStatusCode.OK);
    }
}

sealed class TestTimeProvider(DateTimeOffset startUtc) : TimeProvider
{
    private DateTimeOffset _utc = startUtc;
    private long _ticks = TimeSpan.FromMinutes(10).Ticks;

    public void Advance(TimeSpan delta)
    {
        _utc += delta;
        _ticks += delta.Ticks;
    }

    public override DateTimeOffset GetUtcNow() => _utc;
    public override long GetTimestamp() => _ticks;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
}

sealed class UsageRpcMockHandler : HttpMessageHandler
{
    public int Calls { get; private set; }
    public string LastPath { get; private set; } = "";
    public string LastBearer { get; private set; } = "";
    public string LastBody { get; private set; } = "";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Calls++;
        LastPath = request.RequestUri?.AbsolutePath ?? "";
        LastBearer = request.Headers.Authorization?.Parameter ?? "";
        LastBody = request.Content != null ? await request.Content.ReadAsStringAsync(token) : "";
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"accepted\":true,\"awardedSeconds\":15}", Encoding.UTF8, "application/json")
        };
    }
}
