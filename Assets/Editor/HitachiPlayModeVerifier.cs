using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class HitachiPlayModeVerifier
{
    const string ReportPath = "Logs/HitachiPlayModeVerification.txt";
    const string TriggerPath = "Temp/run_hitachi_verify.flag";
    const string StateKey = "AJ.HitachiVerify.Step";
    const string LogKey = "AJ.HitachiVerify.Log";
    const string TimerKey = "AJ.HitachiVerify.WaitStart";
    const string PrevElapsedKey = "AJ.HitachiVerify.PrevElapsed";
    const string ScreenshotDir = "Logs/VerifyScreenshots";

    static HitachiPlayModeVerifier()
    {
        EditorApplication.update += Tick;
    }

    [MenuItem("Training/Verify Hitachi Play Mode")]
    public static void StartVerification()
    {
        SessionState.SetInt(StateKey, 1);
        SessionState.SetString(LogKey, "");
        SessionState.SetFloat(TimerKey, 0f);
        SessionState.SetFloat(PrevElapsedKey, 0f);

        if (!EditorApplication.isPlaying)
        {
            if (EditorSceneManager.GetActiveScene().path != "Assets/Scenes/SampleScene.unity")
                EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            EditorApplication.isPlaying = true;
        }
    }

    static void AppendLog(string line)
    {
        string cur = SessionState.GetString(LogKey, "");
        SessionState.SetString(LogKey, cur + line + "\n");
        Debug.Log("[HitachiVerify] " + line);
    }

    static void Fail(string reason)
    {
        AppendLog("FAIL: " + reason);
        FinishRun(false);
    }

    static void FinishRun(bool passed)
    {
        AppendLog(passed ? "OVERALL: PASS" : "OVERALL: FAIL");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, SessionState.GetString(LogKey, ""), Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Debug.LogError("[HitachiVerify] Could not write report: " + ex);
        }

        SessionState.SetInt(StateKey, 0);
        if (EditorApplication.isPlaying)
            EditorApplication.isPlaying = false;
    }

    static void Tick()
    {
        int step = SessionState.GetInt(StateKey, 0);

        // Allow automated trigger via sentinel file once Unity compiles/updates.
        if (step == 0 && !EditorApplication.isCompiling && File.Exists(TriggerPath))
        {
            try { File.Delete(TriggerPath); } catch { }
            StartVerification();
            return;
        }

        if (step == 0) return;
        if (!EditorApplication.isPlaying) return;

        var yard = UnityEngine.Object.FindAnyObjectByType<DesertYard>();
        if (yard == null) return;

        try
        {
            switch (step)
            {
                case 1:
                    RunStaticAndControlChecks(yard);
                    AppendLog(yard.VerifyCab());
                    // Begin HIT run and wait real Play Mode time before measuring.
                    yard.Begin();
                    DriveHitachiToTarget(yard);
                    SessionState.SetFloat(TimerKey, Time.realtimeSinceStartup);
                    SessionState.SetInt(StateKey, 2);
                    break;

                case 2:
                    // Wait >= 0.35s in Play Mode so the run timer clearly advances.
                    if (yard.CurrentRunTime < 0.35 && Time.realtimeSinceStartup - SessionState.GetFloat(TimerKey, 0f) < 8f)
                        return;

                    double preFinishRunTime = yard.CurrentRunTime;
                    float preFinishDist = yard.CurrentDistance;
                    CaptureShot("01_hitachi_hit_pose.png");
                    yard.Finish();

                    if (yard.CurrentPage != DesertYard.Page.Results)
                    {
                        Fail($"Expected Page.Results after HIT Finish(), got {yard.CurrentPage}");
                        return;
                    }
                    if (yard.LastError > yard.TargetRadius)
                    {
                        Fail($"HIT check failed: error {yard.LastError:F4}m > radius {yard.TargetRadius:F2}m");
                        return;
                    }
                    if (yard.LastElapsed < 0.25)
                    {
                        Fail($"HIT timer did not advance sufficiently: {yard.LastElapsed:F3}s");
                        return;
                    }
                    AppendLog($"PASS [PlayMode HIT]: page=Results, tipError={yard.LastError:F4}m (<= {yard.TargetRadius:F2}m), elapsed={yard.LastElapsed:F3}s (preFinish={preFinishRunTime:F3}s, dist={preFinishDist:F4}m)");
                    SessionState.SetFloat(PrevElapsedKey, (float)yard.LastElapsed);

                    // Now test RETRY (same Begin() called by Results -> Retry button).
                    yard.Begin();
                    var poseAfterRetry = yard.CurrentJointAngles;
                    double runTimeImmediatelyAfterRetry = yard.CurrentRunTime;
                    float distAfterRetry = yard.CurrentDistance;

                    bool poseResetOk =
                        Mathf.Approximately(poseAfterRetry.elevation, 36f) &&
                        Mathf.Approximately(poseAfterRetry.extension, -82f) &&
                        Mathf.Approximately(poseAfterRetry.curl, -29f) &&
                        Mathf.Approximately(poseAfterRetry.swing, -14f);
                    if (!poseResetOk)
                    {
                        Fail($"Retry did not reset joint angles: got {poseAfterRetry}");
                        return;
                    }
                    if (runTimeImmediatelyAfterRetry >= 0.1 || runTimeImmediatelyAfterRetry >= SessionState.GetFloat(PrevElapsedKey, 0f))
                    {
                        Fail($"Retry did not reset timer: runTime={runTimeImmediatelyAfterRetry:F4}s vs prevElapsed={SessionState.GetFloat(PrevElapsedKey, 0f):F4}s");
                        return;
                    }
                    if (distAfterRetry <= yard.TargetRadius)
                    {
                        Fail($"Retry pose unexpectedly inside ring: dist={distAfterRetry:F4}m");
                        return;
                    }
                    AppendLog($"PASS [PlayMode Retry]: page=Run, poseReset=({poseAfterRetry.elevation:F0},{poseAfterRetry.extension:F0},{poseAfterRetry.curl:F0},{poseAfterRetry.swing:F0}), timerReset={runTimeImmediatelyAfterRetry:F4}s (< prev {SessionState.GetFloat(PrevElapsedKey, 0f):F3}s), dist={distAfterRetry:F3}m");

                    SessionState.SetFloat(TimerKey, Time.realtimeSinceStartup);
                    SessionState.SetInt(StateKey, 3);
                    break;

                case 3:
                    // Wait >= 0.25s in Play Mode, verify timer resumed from 0, then measure MISS from reset pose.
                    if (yard.CurrentRunTime < 0.25 && Time.realtimeSinceStartup - SessionState.GetFloat(TimerKey, 0f) < 8f)
                        return;

                    CaptureShot("02_hitachi_miss_pose.png");
                    yard.Finish();
                    if (yard.CurrentPage != DesertYard.Page.Results)
                    {
                        Fail($"Expected Page.Results after MISS Finish(), got {yard.CurrentPage}");
                        return;
                    }
                    if (yard.LastError <= yard.TargetRadius)
                    {
                        Fail($"MISS check failed: error {yard.LastError:F4}m <= radius {yard.TargetRadius:F2}m");
                        return;
                    }
                    if (yard.LastElapsed < 0.15)
                    {
                        Fail($"MISS timer did not advance after Retry: {yard.LastElapsed:F3}s");
                        return;
                    }
                    AppendLog($"PASS [PlayMode MISS]: page=Results, tipError={yard.LastError:F4}m (> {yard.TargetRadius:F2}m), elapsed={yard.LastElapsed:F3}s");

                    // Verify preserved working Placeholder model also works and reaches the ring.
                    VerifyPlaceholderPreserved(yard);

                    // Restore default Hitachi model and Login page.
                    yard.SwitchModel(true);
                    yard.ResetPose();
                    yard.Go(DesertYard.Page.Login);
                    FinishRun(true);
                    break;
            }
        }
        catch (Exception ex)
        {
            Fail($"Exception at step {step}: {ex}");
        }
    }

    static void RunStaticAndControlChecks(DesertYard yard)
    {
        AppendLog($"Start verification at {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        if (!yard.IsHitachiAvailable || !yard.IsUsingHitachi)
            throw new Exception($"Hitachi model not active: available={yard.IsHitachiAvailable}, using={yard.IsUsingHitachi}");

        var renderers = yard.transform.Find("HitachiRig")?.GetComponentsInChildren<MeshRenderer>(false);
        if (renderers == null || renderers.Length == 0)
            throw new Exception("HitachiRig has no active MeshRenderers.");
        AppendLog($"PASS [Hitachi Loaded]: activeMeshRenderers={renderers.Length}, teethRest={yard.HitachiTeethRestPos:F4}, toothVerts={yard.HitachiTeethVertexCount}, toothSpanX={yard.HitachiTeethSpanX:F3}m");

        if (yard.HitachiTeethVertexCount < 20 || yard.HitachiTeethSpanX < 0.5f)
            throw new Exception($"Bucket teeth measurement looks invalid: count={yard.HitachiTeethVertexCount}, spanX={yard.HitachiTeethSpanX:F3}");

        // Verify initial page is Login (preserving login-to-results flow).
        if (yard.CurrentPage != DesertYard.Page.Login)
            throw new Exception($"Expected initial page Login, got {yard.CurrentPage}");
        yard.Go(DesertYard.Page.Menu);
        yard.Go(DesertYard.Page.Brief);
        AppendLog("PASS [Flow]: Login -> Menu -> Brief transitions preserved.");

        // Verify all 4 articulated axes wired to existing controls (W/S, I/K, J/L, A/D).
        yard.ResetPose();
        var j = yard.ActiveJoints;
        Vector3 p0 = yard.TipWorldPosition;
        Quaternion boom0 = j.boom.localRotation;
        yard.Nudge(0); // W: boom up
        if (j.boom.localRotation == boom0 || yard.TipWorldPosition.y <= p0.y)
            throw new Exception($"W (Boom up) failed: p0={p0}, p1={yard.TipWorldPosition}");
        yard.Nudge(1); // S: boom down

        p0 = yard.TipWorldPosition;
        Quaternion stick0 = j.stick.localRotation;
        yard.Nudge(2); // I: stick out
        if (j.stick.localRotation == stick0 || Vector3.Distance(yard.TipWorldPosition, p0) < 0.02f)
            throw new Exception($"I (Stick out) failed: p0={p0}, p1={yard.TipWorldPosition}");
        yard.Nudge(3); // K: stick in

        p0 = yard.TipWorldPosition;
        Quaternion bucket0 = j.bucket.localRotation;
        yard.Nudge(5); // L: bucket open
        if (j.bucket.localRotation == bucket0 || Vector3.Distance(yard.TipWorldPosition, p0) < 0.01f)
            throw new Exception($"L (Bucket open) failed: p0={p0}, p1={yard.TipWorldPosition}");
        yard.Nudge(4); // J: bucket curl

        p0 = yard.TipWorldPosition;
        Quaternion tower0 = j.tower.localRotation;
        yard.Nudge(7); // D: swing right
        if (j.tower.localRotation == tower0 || yard.TipWorldPosition.x <= p0.x)
            throw new Exception($"D (Swing right) failed: p0={p0}, p1={yard.TipWorldPosition}");
        yard.Nudge(6); // A: swing left

        AppendLog("PASS [Controls]: Hitachi boom (W/S), stick (I/K), bucket (J/L), and swing (A/D) all move joints and teeth tip in expected directions.");
    }

    static void DriveHitachiToTarget(DesertYard yard)
    {
        // Starting from ResetPose (36, -82, -29, -14), apply ONLY real existing control nudges:
        // S x 11 (elev 36 -> 14), K x 4 (ext -82 -> -90), L x 12 (curl -29 -> -5), D x 7 (swing -14 -> 0)
        for (int i = 0; i < 11; i++) yard.Nudge(1); // S
        for (int i = 0; i < 4; i++)  yard.Nudge(3); // K
        for (int i = 0; i < 12; i++) yard.Nudge(5); // L
        for (int i = 0; i < 7; i++)  yard.Nudge(7); // D
        AppendLog($"[Reach Check] Hitachi teeth at {yard.TipWorldPosition:F3}, target={yard.TargetWorldPosition:F3}, distance={yard.CurrentDistance:F4}m (radius={yard.TargetRadius:F2}m)");
    }

    static void VerifyPlaceholderPreserved(DesertYard yard)
    {
        yard.SwitchModel(false);
        if (yard.IsUsingHitachi)
            throw new Exception("Failed to switch back to Placeholder model.");
        yard.Begin();
        // Placeholder reachable via S x 8 (36 -> 20), D x 7 (-14 -> 0)
        for (int i = 0; i < 8; i++) yard.Nudge(1);
        for (int i = 0; i < 7; i++) yard.Nudge(7);
        float phDist = yard.CurrentDistance;
        if (phDist > yard.TargetRadius)
            throw new Exception($"Placeholder reachability broken: dist={phDist:F4}m");
        AppendLog($"PASS [Placeholder Preserved]: switched to Placeholder, reached target at {phDist:F4}m (<= {yard.TargetRadius:F2}m).");
    }

    static void CaptureShot(string filename)
    {
        try
        {
            Directory.CreateDirectory(ScreenshotDir);
            var cam = Camera.main;
            if (!cam) return;
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            File.WriteAllBytes(Path.Combine(ScreenshotDir, filename), tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }
        catch (Exception ex)
        {
            AppendLog("WARN [Screenshot]: " + ex.Message);
        }
    }
}

