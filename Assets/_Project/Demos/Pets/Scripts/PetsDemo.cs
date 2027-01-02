using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos.Pets
{
    // Animals that live in the user's room: Bramble, a cat, and Thistle, a parrot. Its window has their faces. Picking one brings that animal into the room, in front of the user, and
    // rings its face while it's there; picking it again sends it away. They go on by themselves (Pet), and are there to be turned to. Which were in the room is remembered. Logs [Pets].
    public class PetsDemo : Demo
    {
        [SerializeField] Shader m_Fur;
        [SerializeField] Shader m_Feather;
        [SerializeField] Shader m_Solid;
        [SerializeField] Shader m_Catcher;

        // Bit by bit, those that are in the room.
        const string k_OutKey = "Pets.Out";
        static readonly Vector2 k_Size = new(440f, 330f);
        const float k_Face = 124f;
        static readonly Color k_Away = new(0.42f, 0.43f, 0.46f);

        // One of them, and its face in the window.
        sealed class Kind
        {
            public string Name;
            // Made from scratch, beside everything else.
            public Func<Task> Make;
            public Func<Pet> Begin;
            public Task Shape;
            // The log knows that it couldn't come.
            public bool IsTold;
            public bool IsOut;
            public Pet Life;
            public M3Button Button;
            public RawImage Picture;
            public TMP_Text Doing;
        }

        CoreServices m_Core;
        readonly List<Kind> m_Kinds = new();
        readonly List<Pet> m_Everyone = new();
        bool m_IsHidden;
        RectTransform m_Panel;
        M3Button m_Call;

        public override float BackgroundSeconds => 0.5f;
        public override bool RunsAsleep => true;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            BuildPanel();
            var out_ = PlayerPrefs.GetInt(k_OutKey, 1);
            for (var i = 0; i < m_Kinds.Count; i++)
                Put(m_Kinds[i], (out_ >> i & 1) != 0);
        }

        public override void OnDemoExit(CoreServices core)
        {
            foreach (var kind in m_Kinds)
                Put(kind, false);
            m_Core = null;
        }

        public override void OnHidden(bool hidden)
        {
            m_IsHidden = hidden;
            foreach (var kind in m_Kinds)
                if (kind.Life != null)
                    kind.Life.gameObject.SetActive(!hidden);
        }

        void BuildPanel()
        {
            Add<BrambleShape, BrambleLife>("Bramble", BrambleShape.Make, (life, shape) => life.Initialize(shape, m_Fur, m_Solid, m_Catcher, m_Core.Head, m_Core.RoomMesh, Hand, Environment.TickCount));
            Add<ThistleShape, ThistleLife>("Thistle", ThistleShape.Make, (life, shape) => life.Initialize(shape, m_Feather, m_Solid, m_Catcher, m_Core.Head, m_Core.RoomMesh, Hand, Environment.TickCount));

            m_Panel = WorldUi.Panel("Pets Window", transform, k_Size, M3Theme.k_PanelDistance);
            M3.Text("Title", m_Panel, "Pets", M3Theme.Type.TitleLarge, new Vector2(0f, 134f), new Vector2(392f, 30f));
            for (var i = 0; i < m_Kinds.Count; i++)
            {
                var kind = m_Kinds[i];
                var x = (i - (m_Kinds.Count - 1) / 2f) * 202f;
                (kind.Button, kind.Picture) = M3.Portrait(kind.Name, m_Panel, AppLogo.For("pet-" + kind.Name.ToLowerInvariant()), new Vector2(x, 42f), k_Face, () => Pick(kind));
                M3.Text("Name", m_Panel, kind.Name, M3Theme.Type.TitleMedium, new Vector2(x, -38f), new Vector2(190f, 26f));
                kind.Doing = M3.Text("Doing", m_Panel, "", M3Theme.Type.BodyMedium, new Vector2(x, -62f), new Vector2(196f, 22f), M3Theme.OnSurfaceVariant);
                Show(kind);
            }
            m_Call = M3.Button("Call", m_Panel, "Call them over", M3Button.Variant.Filled, new Vector2(0f, -118f), Call, "pets", 220f);
            m_Call.Interactable = false;
        }

        void Add<TShape, TLife>(string name, Func<TShape> make, Action<TLife, TShape> start) where TLife : Pet
        {
            Task<TShape> shape = null;
            m_Kinds.Add(new Kind { Name = name, Make = () => shape = Task.Run(make), Begin = () =>
            {
                var life = new GameObject(name).AddComponent<TLife>();
                try
                {
                    start(life, shape.Result);
                }
                catch
                {
                    PetParts.Free(life.gameObject);
                    throw;
                }
                return life;
            } });
        }

        void Pick(Kind kind)
        {
            // It couldn't come, and is asked again.
            if (kind.IsOut && kind.Shape is { IsFaulted: true })
            {
                Make(kind);
                return;
            }
            Put(kind, !kind.IsOut);
            var out_ = 0;
            for (var i = 0; i < m_Kinds.Count; i++)
                out_ |= m_Kinds[i].IsOut ? 1 << i : 0;
            PlayerPrefs.SetInt(k_OutKey, out_);
            PlayerPrefs.Save();
        }

        // Into the room, or out of it.
        void Put(Kind kind, bool isOut)
        {
            if (kind.IsOut == isOut)
                return;
            kind.IsOut = isOut;
            if (isOut)
            {
                if (kind.Shape is null or { IsFaulted: true })
                    Make(kind);
            }
            else if (kind.Life != null)
            {
                m_Everyone.Remove(kind.Life);
                Destroy(kind.Life.gameObject);
                kind.Life = null;
            }
            Debug.Log($"[Pets] {kind.Name} {(isOut ? "comes into" : "leaves")} the room");
            Show(kind);
        }

        static void Make(Kind kind)
        {
            kind.IsTold = false;
            kind.Shape = kind.Make();
        }

        // What's made of its shape. If that fails it counts as one that couldn't come, and isn't tried over and over.
        void Begin(Kind kind)
        {
            try
            {
                kind.Life = kind.Begin();
            }
            catch (Exception exception)
            {
                kind.Shape = Task.FromException(exception);
                return;
            }
            kind.Life.Everyone = m_Everyone;
            m_Everyone.Add(kind.Life);
            kind.Life.gameObject.SetActive(!m_IsHidden);
        }

        void Call()
        {
            foreach (var pet in m_Everyone)
                pet.Call();
        }

        void Update()
        {
            if (m_Core == null)
                return;
            var anyone = false;
            foreach (var kind in m_Kinds)
            {
                if (kind.IsOut && kind.Life == null && kind.Shape is { IsCompletedSuccessfully: true })
                    Begin(kind);
                if (!kind.IsTold && kind.Shape is { IsFaulted: true } failed)
                {
                    kind.IsTold = true;
                    Debug.LogError($"[Pets] {kind.Name} couldn't come: {failed.Exception?.GetBaseException()}");
                }
                anyone |= kind.Life != null && kind.Life.IsHere;
                Show(kind);
            }
            if (m_Call.Interactable != anyone)
                m_Call.Interactable = anyone;
        }

        // Its face: ringed and in full color while it's in the room, and what it's up to.
        static void Show(Kind kind)
        {
            if (kind.Button.Selected != kind.IsOut)
                kind.Button.Selected = kind.IsOut;
            var color = kind.IsOut ? Color.white : k_Away;
            if (kind.Picture.color != color)
                kind.Picture.color = color;
            var words = Words(kind.IsOut, kind.Shape is { IsFaulted: true }, kind.Life != null, kind.Life != null && kind.Life.IsHere, kind.Life != null && kind.Life.IsHere ? kind.Life.Doing : "");
            if (kind.Doing.text != words)
                kind.Doing.text = words;
        }

#if UNITY_EDITOR
        // For UiPreview: as if this one were in the room.
        void Preview(int which, string doing)
        {
            var kind = m_Kinds[which];
            kind.IsOut = true;
            Show(kind);
            kind.Doing.text = doing;
        }
#endif

        // Public, for testing.
        public static string Words(bool isOut, bool failed, bool ready, bool isHere, string doing) =>
            !isOut ? "Pick to bring in" : failed ? "Couldn't come: pick again" : !ready ? "On the way…" : !isHere ? "Look at your floor" : doing;

        // The middle of the palm.
        Vector3? Hand()
        {
            var tracker = m_Core != null ? m_Core.HandTracker : null;
            if (tracker == null || !tracker.isActiveAndEnabled || !tracker.IsTracking)
                return null;
            var joints = tracker.Joints;
            return (joints[0] + joints[5] + joints[17]) / 3f;
        }
    }
}
