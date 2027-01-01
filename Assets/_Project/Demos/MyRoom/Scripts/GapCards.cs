using System;
using System.Collections.Generic;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using CardboardXR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos.MyRoom
{
    // Marks the places in the room's walls that the scan has nothing of, each with a card on the wall that asks whether it's to be filled or left open. They stay on the wall. While
    // walking around, only those that weren't answered yet are there; over the real room, with the tidy copy, all are, to change an answer.
    public class GapCards : MonoBehaviour
    {
        // The card is as large as a window would be that far away, but no larger than this.
        static readonly Vector2 k_Card = new(304f, 124f);
        const float k_Nearest = 1f;
        const float k_Farthest = 4f;
        // Off the wall, in meters, so they don't flicker with it.
        const float k_Off = 0.015f;
        const float k_PerMeter = 100f;
        static readonly Color k_Ask = new(1f, 0.62f, 0.12f, 0.42f);
        static readonly Color k_Filled = new(0.45f, 0.62f, 1f, 0.22f);
        static readonly Color k_Open = new(0.35f, 0.9f, 0.5f, 0.22f);

        sealed class Card
        {
            public Transform Patch;
            public RectTransform Panel;
            public M3Canvas Canvas;
            public float Distance;
            public RoomGap Gap;
        }

        readonly List<Card> m_Cards = new();
        IReadOnlyList<RoomGap> m_Shown;
        bool m_WithAnswered;

        // How many haven't been answered.
        public static int Unanswered(IReadOnlyList<RoomGap> gaps)
        {
            var count = 0;
            foreach (var gap in gaps)
                count += gap.choice == GapChoice.Undecided ? 1 : 0;
            return count;
        }

        // Every frame while they're wanted; null gaps takes them away. room: where the room's own space is.
        public void Show(IReadOnlyList<RoomGap> gaps, bool withAnswered, Pose room, Vector3 eyes, Action<int, GapChoice> choose)
        {
            if (gaps != m_Shown || withAnswered != m_WithAnswered)
            {
                foreach (var card in m_Cards)
                {
                    Destroy(card.Patch.gameObject);
                    Destroy(card.Panel.gameObject);
                }
                m_Cards.Clear();
                m_Shown = gaps;
                m_WithAnswered = withAnswered;
                for (var i = 0; gaps != null && i < gaps.Count; i++)
                    if (withAnswered || gaps[i].choice == GapChoice.Undecided)
                        m_Cards.Add(Make(gaps[i], i, choose));
            }
            foreach (var card in m_Cards)
                Put(card, room, eyes);
        }

        Card Make(RoomGap gap, int index, Action<int, GapChoice> choose)
        {
            var patch = new GameObject($"Gap {index + 1}", typeof(RectTransform));
            patch.transform.SetParent(transform, false);
            patch.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            patch.transform.localScale = Vector3.one / k_PerMeter;
            ((RectTransform)patch.transform).sizeDelta = k_PerMeter * gap.size;
            var image = patch.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = gap.choice switch { GapChoice.Undecided => k_Ask, GapChoice.Fill => k_Filled, _ => k_Open };

            var panel = M3.Canvas($"Gap {index + 1} Card", transform, k_Card, k_Nearest, M3Theme.SurfaceContainerHigh);
            panel.gameObject.AddComponent<GazeCanvas>();
            M3.Text("Question", panel, Question(gap.choice), M3Theme.Type.BodyLarge, new Vector2(0f, 32f), new Vector2(k_Card.x - 24f, 36f));
            Answer("Fill", GapChoice.Fill, -74f);
            Answer("Leave open", GapChoice.LeaveOpen, 74f);
            return new Card { Patch = patch.transform, Panel = panel, Canvas = panel.GetComponent<M3Canvas>(), Gap = gap };

            void Answer(string label, GapChoice choice, float x) => M3.Button(label, panel, label,
                gap.choice == choice ? M3Button.Variant.Filled : M3Button.Variant.Tonal, new Vector2(x, -24f), () => choose(index, choice), null, 136f);
        }

        // Public, for testing.
        public static string Question(GapChoice choice) => choice switch
        {
            GapChoice.Undecided => "Not scanned. Is it solid?",
            GapChoice.Fill => "Filled",
            _ => "Left open",
        };

        static void Put(Card card, Pose room, Vector3 eyes)
        {
            var at = new Pose(card.Gap.position, card.Gap.rotation).GetTransformedBy(room);
            var off = at.rotation * Vector3.back * k_Off;
            card.Patch.SetPositionAndRotation(at.position + off, at.rotation);
            card.Panel.SetPositionAndRotation(at.position + 2f * off, at.rotation);
            // Only when that changes enough to see, as walking would have it redrawn all the time.
            var distance = Mathf.Clamp(Vector3.Distance(eyes, at.position), k_Nearest, k_Farthest);
            if (Mathf.Abs(distance - card.Distance) < 0.15f * card.Distance)
                return;
            card.Distance = distance;
            card.Canvas.SetDistance(distance);
        }
    }
}
