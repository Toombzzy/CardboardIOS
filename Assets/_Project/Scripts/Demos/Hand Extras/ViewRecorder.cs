using System;
using System.Runtime.InteropServices;
using CardboardXR.Stereo;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Demos
{
    // Records what the user sees as an ordinary video, one view rather than the phone's two, and saves it to their photos (CardboardXRRecorder.mm). It
    // takes the left eye's picture, which is drawn anyway, before the lenses' bending, cuts a wide piece out of its middle, and has the graphics chip hand it over
    // when it's done with it, so nothing waits. Half of the frames is enough for a smooth video, as long as they're evenly apart (RecordClock). The recording has the sound Unity
    // plays, such as games'; what a web page plays or draws over the view isn't in it. RecordButton starts and stops it. Logs [Recorder].
    public class ViewRecorder : MonoBehaviour
    {
        public const int k_Width = 1600;
        public const int k_Height = 900;
        const int k_PerSecond = 30;
        // Pictures on their way back from the graphics chip.
        // It takes them two or three frames, and a busy phone more: with fewer, every hitch left some out.
        const int k_MostOnTheWay = 5;

        // As in the plug-in.
        public enum State
        {
            Idle,
            Recording,
            Saving,
            Saved,
            Failed,
            NotAllowed,
        }

        CoreServices m_Core;
        RenderTexture m_Picture;
        RecordedSound m_Sound;
        double m_Began;
        readonly RecordClock m_Clock = new();
        int m_Taken;
        // Goes up with every recording: what comes in from the last one isn't for this one.
        int m_Which;
        State m_State;

        public static ViewRecorder Instance { get; private set; }

        public bool IsRecording => m_State == State.Recording;
        public float Seconds => IsRecording ? (float)(Time.realtimeSinceStartupAsDouble - m_Began) : 0f;

        public void Initialize(CoreServices core)
        {
            m_Core = core;
            Instance = this;
        }

        void OnDestroy()
        {
            End();
            Release();
            if (Instance == this)
                Instance = null;
        }

        // iOS stops the camera and the graphics then, and may end the app.
        void OnApplicationPause(bool paused)
        {
            if (paused)
                End();
        }

        public void Toggle()
        {
            if (IsRecording)
                End();
            else if (m_State != State.Saving)
                Begin();
        }

        void Begin()
        {
            if (!RecorderNative.k_Available)
            {
                Say("Recording only works on an iPhone");
                return;
            }
            if (!RecorderNative.Start(k_Width, k_Height, k_PerSecond, AudioSettings.outputSampleRate))
            {
                Say("The recording didn't start, try again");
                return;
            }
            m_State = State.Recording;
            m_Began = Time.realtimeSinceStartupAsDouble;
            m_Clock.Begin(Time.unscaledTimeAsDouble);
            m_Taken = 0;
            m_Which++;
            if (m_Picture == null)
                m_Picture = MakePicture();
            MakeRooms();
            m_Sound = GameSound.Listen().gameObject.AddComponent<RecordedSound>();
            Debug.Log($"[Recorder] Recording {k_Width} x {k_Height}, {k_PerSecond} a second");
        }

        void End()
        {
            if (!IsRecording)
                return;
            Debug.Log($"[Recorder] {Seconds:F0} s recorded, {m_Taken} pictures, {RecorderNative.LeftOut()} left out");
            RecorderNative.Stop();
            m_State = State.Saving;
            if (m_Sound != null)
                Destroy(m_Sound);
        }

        void Release()
        {
            DropRooms();
            if (m_Picture == null)
                return;
            m_Picture.Release();
            Destroy(m_Picture);
            m_Picture = null;
        }

        void Update()
        {
            if (m_State is not (State.Recording or State.Saving))
                return;
            var state = (State)RecorderNative.State();
            if (state != m_State)
            {
                OnEnded(state);
                return;
            }
            if (IsRecording)
                Take();
        }

        void OnEnded(State state)
        {
            m_State = state;
            if (m_Sound != null)
                Destroy(m_Sound);
            Release();
            Debug.Log($"[Recorder] {state}");
            Say(state switch
            {
                State.Saved => "Recording saved to Photos",
                State.NotAllowed => "Saved to Files. Allow Photos in iPhone Settings",
                _ => "The recording wasn't saved",
            });
        }

        void Say(string words)
        {
            if (m_Core.Photos != null)
                m_Core.Photos.Say(words);
        }

        // The last frame's picture, once it's time for one.
        void Take()
        {
            // One that can't be taken now is taken a frame later, not a whole turn.
            if (!m_Clock.IsTime(Time.unscaledTimeAsDouble, out var seconds))
                return;
            var room = FreeRoom();
            if (room < 0 || !RecorderNative.Ready() || m_Core.Rig == null || !m_Core.Rig.TryGetEyePicture(out var eye, out var middle))
                return;
            Copy(eye, middle, m_Picture);
            m_InUse[room] = 1;
            m_Clock.Took();
            m_Asked.Enqueue((m_Which, seconds, room));
            AsyncGPUReadback.RequestIntoNativeArray(ref m_Rooms[room], m_Picture, 0, TextureFormat.RGBA32, m_OnPicture ??= OnPicture);
        }

        // What was asked for, oldest first, as they come back in that order: of which recording, and when. Kept here so that no picture leaves any garbage.
        readonly System.Collections.Generic.Queue<(int which, double seconds, int room)> m_Asked = new();

        // Where the pictures come in: the plug-in reads them from there away from the main thread, which once copied 6 MB for each, 30 times a second. Whether each is in use, until it's done with it.
        readonly NativeArray<byte>[] m_Rooms = new NativeArray<byte>[k_MostOnTheWay];
        NativeArray<int> m_InUse;

        void MakeRooms()
        {
            if (m_InUse.IsCreated)
                return;
            m_InUse = new NativeArray<int>(k_MostOnTheWay, Allocator.Persistent);
            for (var i = 0; i < k_MostOnTheWay; i++)
                m_Rooms[i] = new NativeArray<byte>(k_Width * k_Height * 4, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        }

        int FreeRoom()
        {
            for (var i = 0; i < k_MostOnTheWay; i++)
            {
                if (m_InUse[i] == 0)
                    return i;
            }
            return -1;
        }

        // Not while anything may still write or read there; then it's kept for the next recording.
        void DropRooms()
        {
            if (!m_InUse.IsCreated || m_Asked.Count > 0)
                return;
            foreach (var used in m_InUse)
            {
                if (used != 0)
                    return;
            }
            m_InUse.Dispose();
            for (var i = 0; i < k_MostOnTheWay; i++)
                m_Rooms[i].Dispose();
        }
        Action<AsyncGPUReadbackRequest> m_OnPicture;

        void OnPicture(AsyncGPUReadbackRequest request)
        {
            var (which, seconds, room) = m_Asked.Dequeue();
            if (request.hasError || which != m_Which || !IsRecording)
            {
                m_InUse[room] = 0;
                return;
            }
            m_Taken++;
            RecorderNative.Picture(m_Rooms[room], seconds, m_InUse, room);
        }

        public static RenderTexture MakePicture() => new(k_Width, k_Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Recording" };

        static readonly int k_PieceId = Shader.PropertyToID("_Piece");
        static Material s_Swap;

        // Blue where red would be, as videos have it: the picture itself is of the kind that every graphics chip can hand over. Public, for testing.
        public static void Copy(Texture eye, Vector2 middle, RenderTexture into)
        {
            var piece = Piece(new Vector2(eye.width, eye.height), middle, (float)into.width / into.height);
            if (s_Swap == null)
                s_Swap = new Material(Resources.Load<Shader>("Recording")) { hideFlags = HideFlags.HideAndDontSave };
            // Upside down for Unity, whose pictures start with their bottom row: a video starts with its top one.
            s_Swap.SetVector(k_PieceId, new Vector4(piece.width, -piece.height, piece.x, piece.yMax));
            Graphics.Blit(eye, into, s_Swap);
        }

        // The largest piece of a picture in this shape, as near around the middle of the view as it goes, all as shares of the picture. Public, for testing.
        public static Rect Piece(Vector2 picture, Vector2 middle, float shape)
        {
            var size = new Vector2(1f, picture.x / shape / picture.y);
            if (size.y > 1f)
                size = new Vector2(picture.y * shape / picture.x, 1f);
            return new Rect(Mathf.Clamp(middle.x - size.x / 2f, 0f, 1f - size.x), Mathf.Clamp(middle.y - size.y / 2f, 0f, 1f - size.y), size.x, size.y);
        }

        // Which frames a recording takes, and what time it says each was at: that of the screen's own steps of a 60th, not when the phone got round to it, which is some
        // milliseconds off either way and looks like stutter. Public, for testing.
        public sealed class RecordClock
        {
            const double k_Step = 1.0 / 60.0;
            const int k_Every = 60 / k_PerSecond;

            double m_Start;
            long m_Last;
            long m_Now;

            public void Begin(double now)
            {
                m_Start = now;
                m_Last = -k_Every;
                m_Now = 0;
            }

            // now: when this frame began.
            public bool IsTime(double now, out double seconds)
            {
                // Two frames that round to one step are still two.
                m_Now = Math.Max(m_Now + 1, (long)Math.Round((now - m_Start) / k_Step));
                seconds = m_Now * k_Step;
                return m_Now - m_Last >= k_Every;
            }

            public void Took() => m_Last = m_Now;
        }

        // All that Unity plays goes by here, on the sound thread, while recording.
        class RecordedSound : MonoBehaviour
        {
            void OnAudioFilterRead(float[] data, int channels) => RecorderNative.Sound(data, data.Length / channels, channels);
        }
    }

    // Plugins/iOS/CardboardXRRecorder.mm.
    static class RecorderNative
    {
#if UNITY_IOS && !UNITY_EDITOR
        public const bool k_Available = true;
        public static bool Start(int width, int height, int perSecond, int rate) => CardboardXR_RecordStart(width, height, perSecond, rate) != 0;
        public static bool Ready() => CardboardXR_RecordReady() != 0;
        // inUse[which] is set to 0 once the pixels have been read.
        public static unsafe void Picture(NativeArray<byte> pixels, double seconds, NativeArray<int> inUse, int which) =>
            CardboardXR_RecordPicture((IntPtr)pixels.GetUnsafeReadOnlyPtr(), pixels.Length, seconds, (IntPtr)((int*)inUse.GetUnsafePtr() + which));
        public static void Sound(float[] samples, int frames, int channels) => CardboardXR_RecordSound(samples, frames, channels);
        public static void Stop() => CardboardXR_RecordStop();
        public static int State() => CardboardXR_RecordState();
        public static int LeftOut() => CardboardXR_RecordLeftOut();

        [DllImport("__Internal")] static extern int CardboardXR_RecordStart(int width, int height, int perSecond, int rate);
        [DllImport("__Internal")] static extern int CardboardXR_RecordReady();
        [DllImport("__Internal")] static extern void CardboardXR_RecordPicture(IntPtr pixels, int length, double seconds, IntPtr inUse);
        [DllImport("__Internal")] static extern void CardboardXR_RecordSound(float[] samples, int frames, int channels);
        [DllImport("__Internal")] static extern void CardboardXR_RecordStop();
        [DllImport("__Internal")] static extern int CardboardXR_RecordState();
        [DllImport("__Internal")] static extern int CardboardXR_RecordLeftOut();
#else
        public const bool k_Available = false;
        public static bool Start(int width, int height, int perSecond, int rate) => false;
        public static bool Ready() => false;
        public static void Picture(NativeArray<byte> pixels, double seconds, NativeArray<int> inUse, int which) => inUse[which] = 0;
        public static void Sound(float[] samples, int frames, int channels) { }
        public static void Stop() { }
        public static int State() => 0;
        public static int LeftOut() => 0;
#endif
    }
}
