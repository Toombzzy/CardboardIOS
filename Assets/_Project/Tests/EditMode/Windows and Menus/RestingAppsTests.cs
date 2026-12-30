using System.Collections.Generic;
using CardboardXR.Demos;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CardboardXR.Tests
{
    // Three apps running and the others resting, the menu that closes them, windows farther away, and panels that don't float off as the floor is found.
    public class RestingAppsTests
    {
        [Test]
        public void ThreeAppsRunAndTheOneUsedLongestAgoRests()
        {
            Assert.AreEqual(3, DemoManager.k_Running);
            var apps = new List<(bool, bool, int)> { (true, true, 5), (true, true, 2), (true, false, 9) };
            Assert.AreEqual(-1, DemoManager.NextToRest(apps), "three may run");
            apps.Add((true, true, 7));
            Assert.AreEqual(1, DemoManager.NextToRest(apps));
            apps[1] = (false, false, 2);
            Assert.AreEqual(-1, DemoManager.NextToRest(apps), "one that rests isn't counted");
            apps[1] = (true, false, 2);
            Assert.AreEqual(0, DemoManager.NextToRest(apps), "the oldest can't rest, as it has the view");
            Assert.AreEqual(-1, DemoManager.NextToRest(new List<(bool, bool, int)> { (true, false, 1), (true, false, 2), (true, false, 3), (true, false, 4) }));
        }

        [Test]
        public void PlayIsPressedOnceAndOnlyForWhatPlayedBefore()
        {
            var plays = new PlaysOn();
            Assert.IsFalse(plays.Needs(false, 100f), "never rested");
            plays.Sleep(true);
            Assert.IsFalse(plays.Needs(false, 100f), "resting still");
            plays.Wake(100f);
            Assert.IsFalse(plays.Needs(false, 100.5f), "it may go on by itself");
            Assert.IsTrue(plays.Needs(false, 102f));
            Assert.IsFalse(plays.Needs(false, 103f), "a second press would stop it");
            plays.Sleep(true);
            plays.Wake(200f);
            Assert.IsFalse(plays.Needs(true, 202f), "it went on by itself");
            Assert.IsFalse(plays.Needs(false, 203f), "paused by the user since");
            plays.Sleep(false);
            plays.Wake(300f);
            Assert.IsFalse(plays.Needs(false, 302f));
        }

        [Test]
        public void WindowsAreFartherAwayAndLookAsLarge()
        {
            Assert.Greater(WindowRow.k_Distance, M3Theme.k_PanelDistance);
            var head = new Vector3(0.3f, 1.6f, -0.2f);
            var near = new WindowRow();
            var far = new WindowRow();
            near.Aim(head, 30f);
            far.Aim(head, 30f, WindowRow.k_Distance);
            foreach (var at in new[] { Vector2.zero, new Vector2(1.7f, 0f), new Vector2(-1.7f, 0.9f) })
            {
                var (a, b) = (near.InWorld(at).position, far.InWorld(at).position);
                Assert.AreEqual(0f, Vector3.Angle(a - head, b - head), 0.05f, "seen in the same place");
                var farther = Vector3.Distance(b, head) / Vector3.Distance(a, head);
                Assert.AreEqual(WindowRow.k_Distance / M3Theme.k_PanelDistance, farther, 1e-3f);
                // As its canvas is larger by as much.
                Assert.AreEqual(farther, far.DistanceOf(b) / near.DistanceOf(a), 1e-3f);
                Assert.IsTrue(far.TryInRow(b, out var back));
                Assert.Less(Vector2.Distance(at, back), 1e-3f);
            }
        }

        [Test]
        public void AWindowIsInFrontOfAWallNotBehindIt()
        {
            var row = new WindowRow { Clear = (_, way, far) => Mathf.Min(far, 1.8f) };
            row.Aim(Vector3.zero, 0f, WindowRow.k_Distance);
            var place = row.InWorld(new Vector2(0.5f, 0f)).position;
            Assert.Less(place.magnitude, 1.8f);
            Assert.Greater(place.magnitude, 1.4f);
            Assert.IsTrue(row.TryInRow(place, out var at), "still in the row");
            Assert.Less(Vector2.Distance(new Vector2(0.5f, 0f), at), 1e-3f);
            row.Clear = (_, _, _) => 0.2f;
            Assert.Greater(row.InWorld(Vector2.zero).position.magnitude, 1f, "not in the user's face");
        }

        [Test]
        public void WindowsGoInTheMiddleOfTheRoom()
        {
            var head = new Vector3(1f, 1.6f, 1f);
            var (yaw, distance) = WindowRow.Toward(head, 10f, head + new Vector3(1f, -1.6f, 2.4f));
            Assert.AreEqual(Mathf.Atan2(1f, 2.4f) * Mathf.Rad2Deg, yaw, 1e-3f);
            Assert.AreEqual(2.6f, distance, 1e-3f);
            Assert.AreEqual((10f, WindowRow.k_Distance), WindowRow.Toward(head, 10f, null), "the room isn't known");
            Assert.AreEqual((180f, WindowRow.k_Distance), WindowRow.Toward(head, 180f, head + Vector3.forward * 2f), "it's behind them");
            Assert.AreEqual((10f, WindowRow.k_Distance), WindowRow.Toward(head, 10f, head + Vector3.forward * 0.3f), "they stand in it");
            Assert.AreEqual(WindowRow.k_Farthest, WindowRow.Toward(head, 0f, head + Vector3.forward * 9f).distance);
        }

        [Test]
        public void APanelStaysWhereItsSeenWhileTheFloorIsFound()
        {
            var (before, after) = (new Pose(new Vector3(0.2f, 0.1f, 0f), Quaternion.Euler(0f, 20f, 0f)), new Pose(new Vector3(0.5f, -0.3f, 0.4f), Quaternion.Euler(0f, 65f, 0f)));
            var by = HeadPoseFusion.ShiftFrom(before, after);
            var (head, point) = (new Vector3(0f, 1.6f, 0f), new Vector3(0.4f, 1.4f, 1.5f));
            var place = new PanelPlace();
            place.Put(head, point, 15f);
            place.Shift(by);
            Vector3 Moved(Vector3 p) => after.rotation * (Quaternion.Inverse(before.rotation) * (p - before.position)) + after.position;
            Assert.Less(Vector3.Distance(Moved(point), place.Point), 1e-3f);
            Assert.AreEqual(60f, Mathf.DeltaAngle(0f, place.Facing), 1e-2f);
            // The head was moved the same, so it's no walk.
            Assert.IsFalse(place.Walk(Moved(head), 60f, 0.016f));
            Assert.Less(Vector3.Distance(Moved(point), place.Point), 1e-3f);
        }

        [Test]
        public void TheRoomsNoticeIsAboutLevelWithTheEyes()
        {
            var head = new Vector3(2f, 1.5f, -1f);
            var at = SavedRoom.NoticeAt(head, 90f, SavedRoom.k_NoticePitch);
            Assert.That(at.position.y - head.y, Is.InRange(-0.05f, 0.08f));
            Assert.Greater(at.position.x - head.x, 1f);
            Assert.AreEqual(0f, Vector3.Angle(at.rotation * Vector3.up, Vector3.up), 0.01f);
        }

        [Test]
        public void EveryAppFitsInTheMenuOfOpenApps()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<DemoCatalog>("Assets/_Project/Demos/DemoCatalog.asset");
            for (var apps = 1; apps <= catalog.Demos.Count; apps++)
            {
                var size = OpenAppsPanel.Size(apps);
                Assert.Less(size.x, AppLibrary.Size(30).x, "smaller than the app library");
                for (var i = 0; i < apps; i++)
                {
                    var at = OpenAppsPanel.PictureAt(i, apps);
                    Assert.LessOrEqual(Mathf.Abs(at.x) + OpenAppsPanel.k_Picture / 2f, size.x / 2f);
                    Assert.LessOrEqual(Mathf.Abs(at.y) + OpenAppsPanel.k_Picture / 2f, size.y / 2f);
                    for (var j = 0; j < i; j++)
                        Assert.Greater(Vector2.Distance(at, OpenAppsPanel.PictureAt(j, apps)), OpenAppsPanel.k_Picture + 20f);
                }
            }
            // Three apps are smaller still, and the menu looks no larger for being near.
            Assert.Less(OpenAppsPanel.Size(3).y, WorldUi.k_WindowHeight);
            Assert.Less(SettingsSummoner.k_NearDistance, M3Theme.k_OverlayDistance);
        }

        [Test]
        public void ASquareOfAWindowIsItsMiddle()
        {
            var part = WindowPicture.Square(new Rect(0f, 0.2f, 1f, 0.8f), new Vector2(800f, 400f));
            Assert.AreEqual(0.5f, part.width, 1e-4f);
            Assert.AreEqual(0.8f, part.height, 1e-4f);
            Assert.AreEqual(0.5f, part.center.x, 1e-4f);
            Assert.AreEqual(0.6f, part.center.y, 1e-4f);
        }

        [Test]
        public void ARestingWindowIsAsLargeAsTheWindowWithItsBar()
        {
            var window = WorldUi.Panel("Window", null, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            WindowStill still = null;
            try
            {
                WorldUi.Bar("Bar", window, 84f);
                var picture = WindowPicture.Take(window);
                Assert.IsNotNull(picture);
                var catalog = AssetDatabase.LoadAssetAtPath<DemoCatalog>("Assets/_Project/Demos/DemoCatalog.asset");
                still = WindowStill.Make(window, catalog.Demos[0], picture, () => 0f);
                Assert.Less(Vector2.Distance(WindowBar.SizeWith(window), WindowBar.SizeWith((RectTransform)still.transform)), 0.1f,
                    "so its shadow is under the bar, not over it");
            }
            finally
            {
                if (still != null)
                    Object.DestroyImmediate(still.gameObject);
                Object.DestroyImmediate(window.gameObject);
            }
        }

        [Test]
        public void TheMenuKeepsUpWithWhatsOpen()
        {
            var made = new GameObject("Menu", typeof(RectTransform));
            var holder = new GameObject("Holder");
            holder.SetActive(false);
            try
            {
                var menu = holder.AddComponent<OpenAppsPanel>();
                var serialized = new SerializedObject(menu);
                serialized.FindProperty("m_Root").objectReferenceValue = made.transform;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var catalog = AssetDatabase.LoadAssetAtPath<DemoCatalog>("Assets/_Project/Demos/DemoCatalog.asset");
                var (a, b, c) = (catalog.Demos[0], catalog.Demos[1], catalog.Demos[2]);
                int Closes() => System.Array.FindAll(made.GetComponentsInChildren<UnityEngine.UI.Button>(), button => button.name == "Close").Length;
                menu.Fill(new[] { a, b, c });
                Assert.AreEqual(3, Closes());
                var kept = made.transform.Find($"Open {c.Title}");
                menu.Fill(new[] { a, c });
                Assert.AreEqual(2, Closes());
                Assert.AreSame(kept, made.transform.Find($"Open {c.Title}"), "with its picture");
                menu.Fill(new DemoCatalog.Entry[0]);
                Assert.AreEqual(0, Closes());
                Assert.AreEqual("No apps are open", made.GetComponentInChildren<TMPro.TMP_Text>().text);
            }
            finally
            {
                Object.DestroyImmediate(holder);
                Object.DestroyImmediate(made);
            }
        }
    }
}
