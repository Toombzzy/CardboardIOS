using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace CardboardXR.Stereo
{
    // Where something small could walk in the scanned room: over the floor and the tables, around the furniture, never through it. Unity's own navigation makes it from
    // the room's shape, off the main thread, once, and only when something wants to walk (RoomMeshView.Paths). It's all in the room's own space, so AR moving the room a
    // little needs nothing made again.
    public sealed class RoomPaths : IDisposable
    {
        // What walks, in meters: how wide and tall it is, and the step it can climb.
        public const float k_Radius = 0.08f;
        const float k_Height = 0.25f;
        const float k_Climb = 0.04f;
        const float k_Slope = 30f;
        // How fine the room is looked at. Finer takes longer and follows the scan's bumps.
        const float k_Voxel = 0.03f;
        // How far from a place the nearest one to walk on may be.
        const float k_Near = 0.4f;

        readonly NavMeshData m_Data;
        readonly AsyncOperation m_Making;
        readonly NavMeshPath m_Path = new();
        readonly NavMeshBuildSettings m_Settings;
        NavMeshDataInstance m_Instance;
        Vector3[] m_Corners = new Vector3[32];

        // atOnce: waits for it, for tests.
        public RoomPaths(Mesh room, bool atOnce = false)
        {
            m_Settings = NavMesh.CreateSettings();
            m_Settings.agentRadius = k_Radius;
            m_Settings.agentHeight = k_Height;
            m_Settings.agentClimb = k_Climb;
            m_Settings.agentSlope = k_Slope;
            m_Settings.overrideVoxelSize = true;
            m_Settings.voxelSize = k_Voxel;
            m_Settings.minRegionArea = 0.05f;
            // One at a time beside the hands' and the camera's work.
            m_Settings.maxJobWorkers = 1;
            var sources = new List<NavMeshBuildSource>
            {
                new() { shape = NavMeshBuildSourceShape.Mesh, sourceObject = room, transform = Matrix4x4.identity, area = 0 },
            };
            var bounds = room.bounds;
            bounds.Expand(0.5f);
            if (atOnce)
            {
                m_Data = NavMeshBuilder.BuildNavMeshData(m_Settings, sources, bounds, Vector3.zero, Quaternion.identity);
            }
            else
            {
                m_Data = new NavMeshData(m_Settings.agentTypeID);
                m_Making = NavMeshBuilder.UpdateNavMeshDataAsync(m_Data, m_Settings, sources, bounds);
            }
        }

        public bool IsReady
        {
            get
            {
                if (m_Instance.valid)
                    return true;
                if (m_Data == null || m_Making is { isDone: false })
                    return false;
                m_Instance = NavMesh.AddNavMeshData(m_Data);
                return m_Instance.valid;
            }
        }

        NavMeshQueryFilter Filter => new() { agentTypeID = m_Settings.agentTypeID, areaMask = NavMesh.AllAreas };

        // The nearest place to walk on, in the room's space.
        public bool TryNearest(Vector3 inRoom, out Vector3 place)
        {
            place = inRoom;
            if (!IsReady || !NavMesh.SamplePosition(inRoom, out var hit, k_Near, Filter))
                return false;
            place = hit.position;
            return true;
        }

        // The way from one place to another as its corners, the start left out, in the room's space. If there's no way all along, false, and it goes as near as it can.
        public bool TryFind(Vector3 from, Vector3 to, List<Vector3> corners)
        {
            corners.Clear();
            if (!TryNearest(from, out var start) || !TryNearest(to, out var end) || !NavMesh.CalculatePath(start, end, Filter, m_Path))
                return false;
            int count;
            while ((count = m_Path.GetCornersNonAlloc(m_Corners)) == m_Corners.Length)
                Array.Resize(ref m_Corners, 2 * m_Corners.Length);
            for (var i = 1; i < count; i++)
                corners.Add(m_Corners[i]);
            return m_Path.status == NavMeshPathStatus.PathComplete;
        }

        public void Dispose()
        {
            if (m_Making is { isDone: false })
                NavMeshBuilder.Cancel(m_Data);
            if (m_Instance.valid)
                m_Instance.Remove();
            NavMesh.RemoveSettings(m_Settings.agentTypeID);
            if (m_Data == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(m_Data);
            else
                Object.DestroyImmediate(m_Data);
        }
    }
}
