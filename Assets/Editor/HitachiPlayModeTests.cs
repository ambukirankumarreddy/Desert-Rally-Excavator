using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

public class HitachiPlayModeTests
{
    [UnityTest]
    public IEnumerator HitachiRig_Controls_Reach_Hit_Retry_Miss_And_PlaceholderPreserved()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        yield return new EnterPlayMode();

        try
        {
            // Wait a frame for RuntimeInitializeOnLoadMethod (AfterSceneLoad) and Awake().
            yield return null;

            var yard = UnityEngine.Object.FindAnyObjectByType<DesertYard>();
            Assert.IsNotNull(yard, "DesertYard did not auto-spawn in Play Mode.");

            // 1. Hitachi loaded and active by default; Placeholder preserved.
            Assert.IsTrue(yard.IsHitachiAvailable, "Hitachi rig should be available from StreamingAssets/HitachiRig.");
            Assert.IsTrue(yard.IsUsingHitachi, "Hitachi rig should be active by default.");

            var hitachiRoot = yard.transform.Find("HitachiRig");
            var placeholderRoot = yard.transform.Find("PlaceholderRig");
            Assert.IsNotNull(hitachiRoot, "HitachiRig GameObject missing.");
            Assert.IsNotNull(placeholderRoot, "PlaceholderRig GameObject missing (placeholder version must be preserved).");
            Assert.IsTrue(hitachiRoot.gameObject.activeSelf, "HitachiRig should be active.");
            Assert.IsFalse(placeholderRoot.gameObject.activeSelf, "PlaceholderRig should be inactive while Hitachi is active.");

            var hitachiRenderers = hitachiRoot.GetComponentsInChildren<MeshRenderer>(false);
            Assert.Greater(hitachiRenderers.Length, 0, "HitachiRig must have rendered meshes.");

            // 2. Actual bucket teeth measurement check (derived from Obj 4 Bucket mesh vertices).
            Assert.GreaterOrEqual(yard.HitachiTeethVertexCount, 100,
                $"Expected actual bucket teeth tip vertices from Obj 4, got {yard.HitachiTeethVertexCount}.");
            Assert.That(yard.HitachiTeethSpanX, Is.InRange(0.75f, 1.15f),
                $"Expected 4-tooth bucket span ~0.96m, got {yard.HitachiTeethSpanX:F3}m.");

            var joints = yard.ActiveJoints;
            Assert.IsTrue(joints.tip.IsChildOf(joints.bucket), "Tip measurement transform must be child of Bucket.");
            Assert.IsTrue(joints.bucket.IsChildOf(joints.stick), "Bucket must be child of Stick.");
            Assert.IsTrue(joints.stick.IsChildOf(joints.boom), "Stick must be child of Boom.");
            Assert.IsTrue(joints.boom.IsChildOf(joints.tower), "Boom must be child of Swing tower.");

            // 3. Login-to-results flow preserved (initial page is Login).
            Assert.AreEqual(DesertYard.Page.Login, yard.CurrentPage, "Initial page must be Login.");
            yard.Go(DesertYard.Page.Register);
            Assert.AreEqual(DesertYard.Page.Register, yard.CurrentPage);
            yard.Go(DesertYard.Page.Menu);
            Assert.AreEqual(DesertYard.Page.Menu, yard.CurrentPage);
            yard.Go(DesertYard.Page.Brief);
            Assert.AreEqual(DesertYard.Page.Brief, yard.CurrentPage);

            // 4. Verify Boom (W/S), Stick (I/K), Bucket (J/L), and Swing (A/D) controls move Hitachi joints & teeth.
            yard.ResetPose();
            Vector3 p0 = yard.TipWorldPosition;
            Quaternion b0 = joints.boom.localRotation;
            yard.Nudge(0); // W: Boom up
            Assert.AreNotEqual(b0, joints.boom.localRotation, "W should rotate Hitachi boom.");
            Assert.Greater(yard.TipWorldPosition.y, p0.y, "W (Boom up) should raise bucket teeth.");
            yard.Nudge(1); // S: Boom down

            p0 = yard.TipWorldPosition;
            Quaternion s0 = joints.stick.localRotation;
            yard.Nudge(2); // I: Stick out
            Assert.AreNotEqual(s0, joints.stick.localRotation, "I should rotate Hitachi stick.");
            Assert.Greater(Vector3.Distance(yard.TipWorldPosition, p0), 0.02f, "I (Stick out) should move bucket teeth.");
            yard.Nudge(3); // K: Stick in

            p0 = yard.TipWorldPosition;
            Quaternion k0 = joints.bucket.localRotation;
            yard.Nudge(5); // L: Bucket open
            Assert.AreNotEqual(k0, joints.bucket.localRotation, "L should rotate Hitachi bucket.");
            Assert.Greater(Vector3.Distance(yard.TipWorldPosition, p0), 0.01f, "L (Bucket open) should move bucket teeth.");
            yard.Nudge(4); // J: Bucket curl

            p0 = yard.TipWorldPosition;
            Quaternion t0 = joints.tower.localRotation;
            yard.Nudge(7); // D: Swing right
            Assert.AreNotEqual(t0, joints.tower.localRotation, "D should rotate Hitachi swing tower.");
            Assert.Greater(yard.TipWorldPosition.x, p0.x, "D (Swing right) should move bucket teeth toward +X.");
            yard.Nudge(6); // A: Swing left

            // 5. Play Mode HIT verification: begin run, drive teeth into ring using ONLY existing controls.
            yard.Begin();
            Assert.AreEqual(DesertYard.Page.Run, yard.CurrentPage);
            for (int i = 0; i < 11; i++) yard.Nudge(1); // S: elev 36 -> 14
            for (int i = 0; i < 4; i++)  yard.Nudge(3); // K: ext -82 -> -90
            for (int i = 0; i < 12; i++) yard.Nudge(5); // L: curl -29 -> -5
            for (int i = 0; i < 7; i++)  yard.Nudge(7); // D: swing -14 -> 0

            float hitRunDist = yard.CurrentDistance;
            Assert.LessOrEqual(hitRunDist, yard.TargetRadius,
                $"Hitachi bucket teeth could not reach target ring: dist={hitRunDist:F4}m > radius={yard.TargetRadius:F2}m");

            // Wait real Play Mode time so timer clearly advances.
            float waitStart = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - waitStart < 0.35f)
                yield return null;

            CapturePlayModeShot("hitachi_hit.png");

            yard.Finish();
            Assert.AreEqual(DesertYard.Page.Results, yard.CurrentPage, "Finish() should transition to Page.Results.");
            Assert.LessOrEqual(yard.LastError, yard.TargetRadius,
                $"HIT verification failed: LastError={yard.LastError:F4}m > {yard.TargetRadius:F2}m.");
            Assert.Greater(yard.LastElapsed, 0.25,
                $"HIT timer did not advance: LastElapsed={yard.LastElapsed:F3}s.");
            double hitElapsed = yard.LastElapsed;
            float hitError = yard.LastError;
            Debug.Log($"[PLAYMODE_VERIFY] HIT PASS: error={hitError:F4}m (<= {yard.TargetRadius:F2}m), elapsed={hitElapsed:F3}s, teeth={yard.TipWorldPosition:F3}");

            // 6. Play Mode RETRY verification: Retry (Begin) resets pose and timer.
            yard.Begin();
            Assert.AreEqual(DesertYard.Page.Run, yard.CurrentPage, "Retry should return to Page.Run.");
            var resetAngles = yard.CurrentJointAngles;
            Assert.AreEqual(36f, resetAngles.elevation, 1e-3f, "Retry must reset boom elevation to 36.");
            Assert.AreEqual(-82f, resetAngles.extension, 1e-3f, "Retry must reset stick extension to -82.");
            Assert.AreEqual(-29f, resetAngles.curl, 1e-3f, "Retry must reset bucket curl to -29.");
            Assert.AreEqual(-14f, resetAngles.swing, 1e-3f, "Retry must reset swing to -14.");

            double timerRightAfterRetry = yard.CurrentRunTime;
            Assert.Less(timerRightAfterRetry, 0.1, $"Retry must reset timer near 0, got {timerRightAfterRetry:F4}s.");
            Assert.Less(timerRightAfterRetry, hitElapsed, "Retry timer must be less than previous attempt's elapsed time.");
            float distAfterRetry = yard.CurrentDistance;
            Assert.Greater(distAfterRetry, yard.TargetRadius, "Reset pose should start outside target ring.");
            Debug.Log($"[PLAYMODE_VERIFY] RETRY PASS: pose=({resetAngles.elevation:F0},{resetAngles.extension:F0},{resetAngles.curl:F0},{resetAngles.swing:F0}), timerReset={timerRightAfterRetry:F4}s, dist={distAfterRetry:F3}m");

            // 7. Play Mode MISS verification: wait real frames so timer ticks up from 0, then measure outside ring.
            waitStart = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - waitStart < 0.25f)
                yield return null;

            Assert.Greater(yard.CurrentRunTime, timerRightAfterRetry + 0.15,
                "Timer did not advance after Retry.");
            CapturePlayModeShot("hitachi_miss.png");

            yard.Finish();
            Assert.AreEqual(DesertYard.Page.Results, yard.CurrentPage);
            Assert.Greater(yard.LastError, yard.TargetRadius,
                $"MISS verification failed: LastError={yard.LastError:F4}m <= {yard.TargetRadius:F2}m.");
            Assert.Greater(yard.LastElapsed, 0.15,
                $"MISS timer did not advance: LastElapsed={yard.LastElapsed:F3}s.");
            Debug.Log($"[PLAYMODE_VERIFY] MISS PASS: error={yard.LastError:F4}m (> {yard.TargetRadius:F2}m), elapsed={yard.LastElapsed:F3}s");

            // 8. Preserved working Placeholder model check.
            Assert.IsTrue(yard.SwitchModel(false), "Should be able to switch to preserved Placeholder model.");
            Assert.IsFalse(yard.IsUsingHitachi);
            Assert.IsTrue(placeholderRoot.gameObject.activeSelf);
            Assert.IsFalse(hitachiRoot.gameObject.activeSelf);
            yard.Begin();
            for (int i = 0; i < 8; i++) yard.Nudge(1); // S: 36 -> 20
            for (int i = 0; i < 7; i++) yard.Nudge(7); // D: -14 -> 0
            Assert.LessOrEqual(yard.CurrentDistance, yard.TargetRadius,
                $"Placeholder reach broken: dist={yard.CurrentDistance:F4}m");
            Debug.Log($"[PLAYMODE_VERIFY] PLACEHOLDER PASS: dist={yard.CurrentDistance:F4}m (<= {yard.TargetRadius:F2}m)");

            // Restore Hitachi default before exit.
            Assert.IsTrue(yard.SwitchModel(true));
        }
        finally
        {
            // Clean up any default blank-ID PlayerPrefs written during test.
            PlayerPrefs.DeleteKey("AJ.Yard..error");
            PlayerPrefs.DeleteKey("AJ.Yard..time");
            PlayerPrefs.Save();
        }

        yield return new ExitPlayMode();
    }

    static void CapturePlayModeShot(string fileName)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            return;
        var cam = Camera.main;
        if (!cam) return;
        try
        {
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "VerifyScreenshots");
            Directory.CreateDirectory(dir);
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
            File.WriteAllBytes(Path.Combine(dir, fileName), tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[PLAYMODE_VERIFY] Screenshot skipped: " + ex.Message);
        }
    }
}
