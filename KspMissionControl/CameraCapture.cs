using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace KspMissionControl
{
    public struct CameraInfo
    {
        public string name;
        public Transform transform;
        public Part part;
        public float fov;
    }

    public class CameraCapture
    {
        private bool rpmAvailable;
        private Type cameraType;
        private FieldInfo cameraContainerField;
        private FieldInfo cameraNameField;
        private FieldInfo cameraFoVMaxField;

        private List<CameraInfo> cameras = new List<CameraInfo>();
        private Dictionary<int, byte[]> cameraImages = new Dictionary<int, byte[]>();
        private readonly object imageLock = new object();

        private GameObject cameraObj;
        private Camera renderCamera;
        private RenderTexture renderTexture;
        private Texture2D readbackTexture;

        private int cachedCullingMask;
        private bool cullingMaskCached;

        private Vessel lastVessel;
        private int lastPartCount;
        private float captureInterval = 1.5f;
        private float timeSinceLastCapture;

        public void Init()
        {
            rpmAvailable = false;
            foreach (AssemblyLoader.LoadedAssembly loaded in AssemblyLoader.loadedAssemblies)
            {
                try
                {
                    Type t = loaded.assembly.GetType("JSI.JSIExternalCameraSelector");
                    if (t != null)
                    {
                        cameraType = t;
                        cameraContainerField = t.GetField("cameraContainer", BindingFlags.Public | BindingFlags.Instance);
                        cameraNameField = t.GetField("visibleCameraName", BindingFlags.Public | BindingFlags.Instance);
                        cameraFoVMaxField = t.GetField("cameraFoVMax", BindingFlags.Public | BindingFlags.Instance);
                        rpmAvailable = true;
                        Debug.Log("[KspMissionControl] RPM detected, camera capture enabled.");
                        return;
                    }
                }
                catch (Exception)
                {
                    // Skip assemblies that can't be inspected
                }
            }
            Debug.Log("[KspMissionControl] RPM not detected, camera capture disabled.");
        }

        public void UpdateCapture(Vessel vessel)
        {
            if (!rpmAvailable || vessel == null)
                return;

            // Re-discover cameras on vessel change or part count change (docking/staging)
            if (vessel != lastVessel || vessel.Parts.Count != lastPartCount)
            {
                DiscoverCameras(vessel);
                lastVessel = vessel;
                lastPartCount = vessel.Parts.Count;
            }

            if (cameras.Count == 0)
                return;

            timeSinceLastCapture += Time.deltaTime;
            if (timeSinceLastCapture < captureInterval)
                return;
            timeSinceLastCapture = 0f;

            EnsureRenderResources();

            // Render all cameras each cycle
            for (int i = 0; i < cameras.Count; i++)
            {
                RenderCamera(i, cameras[i]);
            }
        }

        private void DiscoverCameras(Vessel vessel)
        {
            cameras.Clear();
            lock (imageLock)
            {
                cameraImages.Clear();
            }

            foreach (Part part in vessel.Parts)
            {
                foreach (PartModule module in part.Modules)
                {
                    if (module.GetType() != cameraType)
                        continue;

                    string containerName = null;
                    string visibleName = null;
                    float fov = 60f;

                    if (cameraContainerField != null)
                        containerName = cameraContainerField.GetValue(module) as string;
                    if (cameraNameField != null)
                        visibleName = cameraNameField.GetValue(module) as string;
                    if (cameraFoVMaxField != null)
                    {
                        object fovVal = cameraFoVMaxField.GetValue(module);
                        if (fovVal is float)
                            fov = (float)fovVal;
                    }

                    Transform camTransform = null;
                    if (!string.IsNullOrEmpty(containerName))
                        camTransform = part.FindModelTransform(containerName);
                    if (camTransform == null)
                        camTransform = part.transform;

                    string name = visibleName;
                    if (string.IsNullOrEmpty(name))
                        name = "Camera " + (cameras.Count + 1);

                    CameraInfo info;
                    info.name = name;
                    info.transform = camTransform;
                    info.part = part;
                    info.fov = fov;
                    cameras.Add(info);
                }
            }

            Debug.Log("[KspMissionControl] Discovered " + cameras.Count + " RPM camera(s).");
        }

        private void EnsureRenderResources()
        {
            if (cameraObj == null)
            {
                cameraObj = new GameObject("KspMissionControl_CameraCapture");
                cameraObj.SetActive(false);
                renderCamera = cameraObj.AddComponent<Camera>();
                renderCamera.enabled = false;
            }

            if (renderTexture == null)
            {
                renderTexture = new RenderTexture(256, 256, 24);
                renderTexture.Create();
            }

            if (readbackTexture == null)
            {
                readbackTexture = new Texture2D(256, 256, TextureFormat.RGB24, false);
            }

            if (!cullingMaskCached)
            {
                Camera kspCam = Camera.allCameras != null ? FindCameraByName("Camera 00") : null;
                if (kspCam != null)
                {
                    cachedCullingMask = kspCam.cullingMask;
                    cullingMaskCached = true;
                }
                else
                {
                    cachedCullingMask = ~0; // All layers as fallback
                }
            }
        }

        private Camera FindCameraByName(string name)
        {
            foreach (Camera cam in Camera.allCameras)
            {
                if (cam.name == name)
                    return cam;
            }
            return null;
        }

        private void RenderCamera(int index, CameraInfo info)
        {
            if (info.transform == null)
                return;

            renderCamera.targetTexture = renderTexture;
            bool cleared = false;

            // Pass 1: Galaxy (starfield / milky way background)
            Camera galaxyCam = FindCameraByName("GalaxyCamera");
            if (galaxyCam != null)
            {
                renderCamera.transform.position = galaxyCam.transform.position;
                renderCamera.transform.rotation = info.transform.rotation;
                renderCamera.fieldOfView = info.fov;
                renderCamera.cullingMask = galaxyCam.cullingMask;
                renderCamera.nearClipPlane = galaxyCam.nearClipPlane;
                renderCamera.farClipPlane = galaxyCam.farClipPlane;
                renderCamera.clearFlags = CameraClearFlags.SolidColor;
                renderCamera.backgroundColor = Color.black;
                renderCamera.Render();
                cleared = true;
            }

            // Pass 2: Scaled space (distant celestial bodies)
            Camera scaledCam = FindCameraByName("Camera ScaledSpace");
            if (scaledCam != null)
            {
                renderCamera.transform.position = scaledCam.transform.position;
                renderCamera.transform.rotation = info.transform.rotation;
                renderCamera.fieldOfView = info.fov;
                renderCamera.cullingMask = scaledCam.cullingMask;
                renderCamera.nearClipPlane = scaledCam.nearClipPlane;
                renderCamera.farClipPlane = scaledCam.farClipPlane;
                renderCamera.clearFlags = cleared ? CameraClearFlags.Depth : CameraClearFlags.SolidColor;
                renderCamera.backgroundColor = Color.black;
                renderCamera.Render();
                cleared = true;
            }

            // Pass 3: Scene (vessel, terrain, nearby objects)
            renderCamera.transform.position = info.transform.position;
            renderCamera.transform.rotation = info.transform.rotation;
            renderCamera.fieldOfView = info.fov;
            renderCamera.cullingMask = cachedCullingMask;
            renderCamera.nearClipPlane = 0.1f;
            renderCamera.farClipPlane = 300000f;
            renderCamera.clearFlags = cleared ? CameraClearFlags.Depth : CameraClearFlags.SolidColor;
            renderCamera.backgroundColor = Color.black;
            renderCamera.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = renderTexture;
            readbackTexture.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
            readbackTexture.Apply();
            RenderTexture.active = prev;

            byte[] jpg = readbackTexture.EncodeToJPG(75);
            lock (imageLock)
            {
                cameraImages[index] = jpg;
            }
        }

        public byte[] GetCameraImage(int index)
        {
            lock (imageLock)
            {
                byte[] data;
                if (cameraImages.TryGetValue(index, out data))
                    return data;
                return null;
            }
        }

        public List<Dictionary<string, object>> GetCameraList()
        {
            var result = new List<Dictionary<string, object>>();
            for (int i = 0; i < cameras.Count; i++)
            {
                var entry = new Dictionary<string, object>();
                entry["index"] = i;
                entry["name"] = cameras[i].name;
                result.Add(entry);
            }
            return result;
        }

        public bool HasCameras()
        {
            return rpmAvailable && cameras.Count > 0;
        }

        public void Cleanup()
        {
            if (renderTexture != null)
            {
                renderTexture.Release();
                UnityEngine.Object.Destroy(renderTexture);
                renderTexture = null;
            }
            if (readbackTexture != null)
            {
                UnityEngine.Object.Destroy(readbackTexture);
                readbackTexture = null;
            }
            if (cameraObj != null)
            {
                UnityEngine.Object.Destroy(cameraObj);
                cameraObj = null;
                renderCamera = null;
            }
        }
    }
}
