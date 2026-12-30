using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Stereo
{
    // Scan my room. ARKit learns the room while it's seen in passthrough, and Save keeps it (SavedRoom). With a room
    // saved it first offers Rescan and Delete room. How the app was showing things before is put back on closing.
    //   Opened from the phone's gear menu (ViewerSetupController) it's for the phone in the hand: one view on the whole
    // screen, with buttons to touch. Opened from an app in the viewer the picture stays as it was, for the lenses, since one
    // view across both of them can't be looked at, and RoomScanPanel shows the words and buttons in the room. Logs [Room].
    public class RoomScanScreen : MonoBehaviour
    {
        const float k_ConfirmSeconds = 4f;
        const float k_CheckSeconds = 0.25f;

        [SerializeField] StereoRig m_Rig;
        [SerializeField] HeadPoseFusion m_Fusion;
        [SerializeField] PassthroughController m_Passthrough;
        [SerializeField] SavedRoom m_Room;
        [SerializeField] RoomMeshScanner m_Scanner;

        enum Step
        {
            Closed,
            // A room is saved: rescan or delete it.
            Choose,
            Scanning,
            Saving,
        }

        Step m_Step;
        GameObject m_Panel;
        TMP_Text m_StatusText;
        GameObject m_ChooseRow;
        GameObject m_ScanRow;
        M3Button m_Delete;
        M3Button m_Save;
        float m_ConfirmUntil;
        float m_ScanStart;
        float m_NextCheck;
        bool m_MeshStarted;
        bool m_WasMono;
        bool m_WasSixDof;
        bool m_WasPassthrough;
        // Counts openings, for a save that finishes after its screen was closed.
        int m_Opening;

        public bool IsOpen => m_Step != Step.Closed;

        // For RoomScanPanel: whether it's used in the viewer, what it says and which buttons it has.
        public bool InViewer { get; private set; }
        public string Status { get; private set; } = "";
        public bool IsChoosing => m_Step == Step.Choose;
        public bool CanSave { get; private set; }
        public string DeleteLabel => m_ConfirmUntil > 0f ? "Delete for good?" : "Delete room";

        // Whether it was closed with a room just saved.
        public event System.Action<bool> Closed;

        public void Open(bool inViewer = false)
        {
            if (IsOpen)
                return;
            if (!m_Room.IsSupported)
            {
                m_Room.Say("Scanning a room only works on an iPhone");
                Closed?.Invoke(false);
                return;
            }
            InViewer = inViewer && !m_Rig.IsMono;
            m_Opening++;
            if (!InViewer)
            {
                Build();
                m_Panel.SetActive(true);
            }
            if (m_Room.HasRoom)
                Choose();
            else
                Scan();
        }

        void Choose()
        {
            m_Step = Step.Choose;
            StopConfirming();
            Show(choose: true);
            Say(m_Room.State == RoomState.Recognized
                ? $"You're in {m_Room.Name}, scanned on {m_Room.SavedAt.ToLocalTime():d MMMM}. Scanning again replaces that scan."
                : $"You have {m_Room.Rooms.Count} scanned {(m_Room.Rooms.Count == 1 ? "room" : "rooms")}. A new scan is added to them. Delete removes {m_Room.Name}.");
        }

        void Say(string status)
        {
            Status = status;
            if (!InViewer)
                m_StatusText.text = status;
        }

        void AllowSave(bool allowed)
        {
            CanSave = allowed;
            if (!InViewer)
                m_Save.Interactable = allowed;
        }

        public void Scan()
        {
            m_Step = Step.Scanning;
            Show(choose: false);
            m_WasMono = m_Rig.IsMono;
            m_WasSixDof = m_Fusion.CurrentMode == HeadPoseFusion.Mode.SixDof;
            m_WasPassthrough = m_Passthrough.IsOn;
            m_Room.BeginScan();
            if (!InViewer)
                m_Rig.SetMono(true);
            m_Fusion.SetMode(HeadPoseFusion.Mode.SixDof);
            m_Passthrough.Choose(true);
            m_MeshStarted = false;
            m_ScanStart = Time.unscaledTime;
            m_NextCheck = 0f;
            Debug.Log("[Room] Scanning");
        }

        void Update()
        {
            if (m_Step == Step.Choose && m_ConfirmUntil > 0f && Time.unscaledTime > m_ConfirmUntil)
                StopConfirming();
            if (m_Step != Step.Scanning || Time.unscaledTime < m_NextCheck)
                return;
            m_NextCheck = Time.unscaledTime + k_CheckSeconds;
            var seconds = Time.unscaledTime - m_ScanStart;
            // Once the session runs.
            if (!m_MeshStarted && Stability.IsTracking)
            {
                m_MeshStarted = true;
                m_Scanner.Begin(m_Fusion.transform.position);
            }
            var mapping = m_Room.Mapping;
            Say(RoomScanAdvice.Text(Stability.IsTracking, Stability.Reason, mapping, seconds));
            AllowSave(RoomScanAdvice.CanSave(Stability.IsTracking, mapping, seconds));
        }

        public async void Save()
        {
            if (m_Step != Step.Scanning || !CanSave)
                return;
            m_Step = Step.Saving;
            AllowSave(false);
            Say("Saving. Hold still.");
            var opening = m_Opening;
            var shape = await m_Scanner.Take();
            var saved = this != null && await m_Room.Save(shape);
            if (this == null || opening != m_Opening || m_Step != Step.Saving)
                return;
            if (!saved)
            {
                m_Step = Step.Scanning;
                m_Scanner.Resume();
                Say("That didn't save. Look around a little more, then try again.");
                m_NextCheck = Time.unscaledTime + 3f;
                return;
            }
            Close(true);
            m_Room.Say($"{m_Room.Name} is saved on this phone. Walk around it in My Room");
        }

        public void Delete()
        {
            if (m_ConfirmUntil <= 0f)
            {
                m_ConfirmUntil = Time.unscaledTime + k_ConfirmSeconds;
                LabelDelete();
                return;
            }
            var name = m_Room.Name;
            m_Room.Delete();
            Close(false);
            m_Room.Say($"{name} is deleted");
        }

        void StopConfirming()
        {
            m_ConfirmUntil = 0f;
            LabelDelete();
        }

        void LabelDelete()
        {
            if (!InViewer)
                m_Delete.Text = DeleteLabel;
        }

        public void Cancel()
        {
            if (IsOpen)
                Close(false);
        }

        void Close(bool saved)
        {
            if (m_Step == Step.Scanning || m_Step == Step.Saving)
            {
                m_Scanner.End();
                m_Room.EndScan();
                m_Rig.SetMono(m_WasMono);
                if (!m_WasPassthrough)
                    m_Passthrough.Choose(false);
                if (!m_WasSixDof)
                    m_Fusion.SetMode(HeadPoseFusion.Mode.ThreeDof);
            }
            m_Step = Step.Closed;
            if (m_Panel != null)
                m_Panel.SetActive(false);
            Closed?.Invoke(saved);
        }

        void Show(bool choose)
        {
            if (!InViewer)
            {
                m_ChooseRow.SetActive(choose);
                m_ScanRow.SetActive(!choose);
            }
            AllowSave(false);
        }

        // A bar along the top saying what to do, and buttons along the bottom, over the picture. Nothing behind them can be
        // pressed meanwhile.
        void Build()
        {
            if (m_Panel != null)
                return;
            var root = ViewerSetupController.PhoneCanvas("Room Scan UI", transform, 110);
            m_Panel = root.gameObject;
            var shield = new GameObject("Shield", typeof(Image));
            shield.transform.SetParent(root, false);
            var shieldRect = (RectTransform)shield.transform;
            shieldRect.anchorMin = Vector2.zero;
            shieldRect.anchorMax = Vector2.one;
            shieldRect.offsetMin = shieldRect.offsetMax = Vector2.zero;
            shield.GetComponent<Image>().color = Color.clear;

            var top = ViewerSetupController.Frame("Top", root, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(620f, 64f));
            var bar = M3.Surface("Status Bar", top, Vector2.zero, new Vector2(620f, 64f), M3Theme.SurfaceContainerHigh, M3Theme.k_ShapeLarge);
            m_StatusText = M3.Text("Status", bar.rectTransform, "", M3Theme.Type.BodyLarge, Vector2.zero, new Vector2(588f, 56f));

            var chooseRow = ViewerSetupController.Frame("Choose", root, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(560f, 56f));
            M3.Button("Close", chooseRow, "Close", M3Button.Variant.Tonal, new Vector2(-190f, 0f), () => Close(false), "close", 170f);
            m_Delete = M3.Button("Delete room", chooseRow, "Delete room", M3Button.Variant.Tonal, new Vector2(5f, 0f), Delete, "delete", 200f);
            M3.Button("Rescan", chooseRow, "Rescan", M3Button.Variant.Filled, new Vector2(200f, 0f), Scan, "refresh", 170f);
            m_ChooseRow = chooseRow.gameObject;

            var scanRow = ViewerSetupController.Frame("Scan", root, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(420f, 56f));
            M3.Button("Cancel", scanRow, "Cancel", M3Button.Variant.Tonal, new Vector2(-100f, 0f), () => Close(false), "close", 180f);
            m_Save = M3.Button("Save", scanRow, "Save", M3Button.Variant.Filled, new Vector2(100f, 0f), Save, "check", 180f);
            m_ScanRow = scanRow.gameObject;
        }
    }
}
