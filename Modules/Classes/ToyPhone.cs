/*
 * ii's Stupid Menu  Modules/Classes/ToyPhone.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using iiMenu.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>A small phone you can hold, use and throw around.</summary>
    public sealed class ToyPhone : MonoBehaviour
    {
        private const string User = "Phone";
        private const float Width = 0.105f, High = 0.215f, Thick = 0.011f, Wide = 440f, Tall = 920f;
        private const int PhotoWidth = 1080, PhotoHeight = 1440;
        private static readonly Color dark = new Color(0.07f, 0.08f, 0.1f), red = new Color(0.8f, 0.22f, 0.2f);

        public static string Folder => $"{PluginInfo.BaseDirectory}/Phone Photos";

        private static ToyPhone phone;

        private readonly ToyGrab grab = new ToyGrab();
        private readonly bool[] triggerHeld = new bool[2];
        private Rigidbody body;
        private ToyPanel panel;
        private Mesh mesh;
        private PhysicsMaterial bouncy;
        private ToyLamp lamp;
        private Transform home, cameraPage, photosPage, clockPage, musicPage, lightPage, page;
        private float fellFor, soundAt;

        private Camera lens;
        private RenderTexture view;
        private bool front, flash, shooting;
        private float viewAt;
        private Image shutterFlash;

        private RawImage photo;
        private Texture2D photoTexture;
        private TextMeshProUGUI photoLabel;
        private List<string> photos = new List<string>();
        private int photoIndex, loading;
        private float deleteUntil;

        private TextMeshProUGUI barTime, homeTime, homeDate, clockTime, clockDate, watch;
        private Transform hourHand, minuteHand, secondHand;
        private float watchStart, watchKept;
        private bool watchRuns;
        private int shownMinute = -1, shownSecond = -1;

        private RawImage cover;
        private TextMeshProUGUI song, artist, songTime, playLabel;
        private RectTransform progress;
        private string shownSong;
        private bool musicOpen;

        public static void Enable()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("click", "shutter");
        }

        public static void UpdatePhone()
        {
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            if (phone == null)
            {
                phone = new GameObject("iiMenu_Phone").AddComponent<ToyPhone>();
                phone.transform.SetParent(ToyWorld.Root, false);
                phone.Build();
                phone.ComeBack();
            }
            phone.Run();
        }

        public static void Disable()
        {
            if (phone != null)
            {
                phone.Clean();
                Destroy(phone.gameObject);
            }
            phone = null;
            ToyWorld.Drop(User);
        }

        #region Body

        private void Build()
        {
            Color32 black = ToyKit.Rgb(24, 25, 29), rim = ToyKit.Rgb(72, 76, 86), glass = ToyKit.Rgb(10, 11, 14);
            GameObject model = new ToyMesh().Box(Vector3.zero, new Vector3(Width, High, Thick), rim).Box(new Vector3(0f, 0f, -Thick * 0.5f), new Vector3(Width * 0.97f, High * 0.985f, 0.001f), black)
                .Box(new Vector3(0f, 0f, Thick * 0.5f), new Vector3(Width * 0.97f, High * 0.985f, 0.001f), ToyKit.Rgb(46, 62, 92)).Box(new Vector3(0.024f, 0.077f, Thick * 0.5f + 0.001f), new Vector3(0.042f, 0.042f, 0.004f), black)
                .Tube(new Vector3(0.033f, 0.086f, Thick * 0.5f), new Vector3(0.033f, 0.086f, Thick * 0.5f + 0.005f), 0.008f, 0.008f, glass, 12).Tube(new Vector3(0.015f, 0.068f, Thick * 0.5f), new Vector3(0.015f, 0.068f, Thick * 0.5f + 0.005f), 0.008f, 0.008f, glass, 12)
                .Tube(new Vector3(0.015f, 0.087f, Thick * 0.5f), new Vector3(0.015f, 0.087f, Thick * 0.5f + 0.004f), 0.004f, 0.004f, ToyKit.Rgb(255, 246, 214), 8).Box(new Vector3(Width * 0.505f, 0.04f, 0f), new Vector3(0.002f, 0.03f, 0.004f), black)
                .Make("Model", transform);
            mesh = model.GetComponent<MeshFilter>().sharedMesh;

            gameObject.layer = ToyPlayer.PropLayer;
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(Width, High, Thick);
            box.material = bouncy = new PhysicsMaterial { bounciness = 0.55f, dynamicFriction = 0.5f, staticFriction = 0.5f, bounceCombine = PhysicsMaterialCombine.Maximum };
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = 0.3f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.isKinematic = true;
            grab.half = new Vector3(Width * 0.5f, High * 0.5f, Thick);

            lamp = new ToyLamp(transform, new Vector3(0.015f, 0.087f, Thick * 0.5f + 0.005f));
            panel = new ToyPanel("Screen", transform, new Vector2(Wide, Tall), Width * 0.93f);
            panel.root.localPosition = Vector3.back * (Thick * 0.5f + 0.0012f);
            BuildPages();
        }

        private void ComeBack()
        {
            Vector3 ahead = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
            if (ahead == Vector3.zero)
                ahead = Vector3.forward;
            fellFor = 0f;
            grab.Release();
            Hold();
            transform.localScale = Vector3.one * ToyPlayer.Scale;
            transform.SetPositionAndRotation(ToyPlayer.Head + (ahead * 0.4f + Vector3.down * 0.1f) * ToyPlayer.Scale, Quaternion.LookRotation(ahead));
        }

        // An interpolated body would pull the phone back to where the physics last had it
        private void Hold()
        {
            body.interpolation = RigidbodyInterpolation.None;
            body.isKinematic = true;
        }

        private void Run()
        {
            transform.localScale = Vector3.one * ToyPlayer.Scale;
            bool wasHeld = grab.Hand >= 0;
            grab.Update(transform);
            bool held = grab.Hand >= 0;
            if (held)
                Hold();
            else if (wasHeld)
            {
                body.position = transform.position;
                body.rotation = transform.rotation;
                body.isKinematic = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.linearVelocity = Vector3.ClampMagnitude(grab.Velocity * 1.25f, 25f);
                body.angularVelocity = Vector3.Cross(Vector3.up, grab.Velocity) * 1.5f;
            }

            fellFor = !held && !body.isKinematic && body.linearVelocity.y < -4f ? fellFor + Time.deltaTime : 0f;
            if (!held && (fellFor > 4f || Vector3.Distance(transform.position, ToyPlayer.Head) > 25f * ToyPlayer.Scale))
                ComeBack();

            panel.Update(grab.Hand);
            if (panel.root == null)
                return;

            for (int i = 0; i < 2; i++)
            {
                bool trigger = ToyPlayer.Trigger(i == 0);
                if (trigger && !triggerHeld[i] && grab.Hand == i && page == cameraPage)
                    Shoot();
                triggerHeld[i] = trigger;
            }

            lamp.Update();
            ShowTime();
            if (page == cameraPage)
                ShowCamera();
            if (page == photosPage && deleteUntil > 0f && Time.unscaledTime > deleteUntil)
                deleteUntil = 0f;
            if (page == musicPage)
                ShowMusic();
        }

        private void OnCollisionEnter(Collision hit)
        {
            float speed = hit.relativeVelocity.magnitude;
            if (speed < 0.8f || Time.time < soundAt || !ToyWorld.Exists)
                return;
            soundAt = Time.time + 0.08f;
            ToyWorld.Play("click", transform.position, Mathf.Clamp01(speed * 0.15f), 0.7f);
        }

        private void Clean()
        {
            grab.Release();
            lamp?.Remove();
            if (musicOpen)
                ToyPlayer.StopSong();
            ToyPlayer.RemoveCamera(lens);
            foreach (Object asset in new Object[] { mesh, bouncy, view, photoTexture })
                if (asset != null)
                    Destroy(asset);
        }

        #endregion

        #region Pages

        private void BuildPages()
        {
            Transform back = panel.Page("Back");
            panel.Box(back, new Rect(0f, 0f, Wide, Tall), dark, 34f);
            home = panel.Page("Home");
            homeTime = panel.Text(home, new Rect(20f, 90f, Wide - 40f, 120f), "", 110f, color: Color.white);
            homeDate = panel.Text(home, new Rect(20f, 205f, Wide - 40f, 44f), "", 30f, color: new Color(1f, 1f, 1f, 0.7f));

            Transform Icon(int slot, string name, Color color, Action open)
            {
                float x = 34f + slot % 3 * 130f, y = 330f + slot / 3 * 170f;
                panel.Button(home, new Rect(x, y, 112f, 112f), "", open, color: color);
                panel.Text(home, new Rect(x - 6f, y + 114f, 124f, 34f), name, 24f, color: Color.white);
                Transform icon = panel.Page(name);
                icon.SetParent(home, false);
                ((RectTransform)icon).anchoredPosition += new Vector2(x, -y);
                return icon;
            }

            Transform camera = Icon(0, "Camera", new Color(0.36f, 0.4f, 0.48f), () => Open(cameraPage));
            panel.Box(camera, new Rect(22f, 36f, 68f, 48f), Color.white, 10f);
            panel.Box(camera, new Rect(42f, 28f, 28f, 14f), Color.white, 5f);
            panel.Box(camera, new Rect(41f, 44f, 30f, 30f), new Color(0.2f, 0.24f, 0.32f), 15f);
            Transform photosIcon = Icon(1, "Photos", new Color(0.2f, 0.55f, 0.85f), () => Open(photosPage));
            panel.Box(photosIcon, new Rect(20f, 28f, 72f, 56f), Color.white, 9f);
            panel.Box(photosIcon, new Rect(68f, 36f, 14f, 14f), new Color(1f, 0.75f, 0.2f), 7f);
            panel.Box(photosIcon, new Rect(34f, 50f, 26f, 26f), new Color(0.25f, 0.65f, 0.4f), 2f, 45f);
            Transform clockIcon = Icon(2, "Clock", new Color(0.14f, 0.15f, 0.18f), () => Open(clockPage));
            panel.Box(clockIcon, new Rect(18f, 18f, 76f, 76f), Color.white, 38f);
            panel.Box(clockIcon, new Rect(53f, 28f, 6f, 30f), dark, 3f);
            panel.Box(clockIcon, new Rect(54f, 53f, 26f, 6f), dark, 3f);
            Transform musicIcon = Icon(3, "Music", new Color(0.86f, 0.26f, 0.42f), () => Open(musicPage));
            panel.Box(musicIcon, new Rect(30f, 66f, 24f, 18f), Color.white, 9f);
            panel.Box(musicIcon, new Rect(64f, 60f, 24f, 18f), Color.white, 9f);
            panel.Box(musicIcon, new Rect(48f, 28f, 6f, 48f), Color.white, 2f);
            panel.Box(musicIcon, new Rect(82f, 22f, 6f, 48f), Color.white, 2f);
            panel.Box(musicIcon, new Rect(48f, 24f, 40f, 10f), Color.white, 2f, 8f);
            Transform lightIcon = Icon(4, "Light", new Color(0.9f, 0.66f, 0.16f), () => Open(lightPage));
            panel.Box(lightIcon, new Rect(44f, 48f, 24f, 44f), Color.white, 5f);
            panel.Box(lightIcon, new Rect(36f, 26f, 40f, 24f), Color.white, 6f);
            panel.Box(lightIcon, new Rect(52f, 56f, 8f, 12f), new Color(0.9f, 0.66f, 0.16f), 4f);

            cameraPage = panel.Page("Camera Page");
            panel.Button(cameraPage, new Rect(24f, 690f, 116f, 70f), "Flip", () => front = !front, () => front);
            panel.Button(cameraPage, new Rect(300f, 690f, 116f, 70f), "Flash", () => flash = !flash, () => flash);
            panel.Button(cameraPage, new Rect(165f, 675f, 110f, 110f), "", Shoot, color: dark);
            panel.Box(cameraPage, new Rect(165f, 675f, 110f, 110f), Color.white, 55f);
            panel.Box(cameraPage, new Rect(173f, 683f, 94f, 94f), dark, 47f);
            panel.Box(cameraPage, new Rect(179f, 689f, 82f, 82f), Color.white, 41f);
            panel.Text(cameraPage, new Rect(20f, 785f, Wide - 40f, 34f), "Or trigger on the hand holding it", 20f, color: new Color(1f, 1f, 1f, 0.5f));

            photosPage = panel.Page("Photos Page");
            panel.Box(photosPage, new Rect(20f, 70f, 400f, 533f), Color.black, 4f);
            photo = panel.Picture(photosPage, new Rect(20f, 70f, 400f, 533f), null);
            photoLabel = panel.Text(photosPage, new Rect(20f, 610f, Wide - 40f, 40f), "", 24f, color: Color.white);
            panel.Button(photosPage, new Rect(20f, 660f, 194f, 74f), "Newer", () => ShowPhoto(photoIndex - 1));
            panel.Button(photosPage, new Rect(226f, 660f, 194f, 74f), "Older", () => ShowPhoto(photoIndex + 1));
            panel.Button(photosPage, new Rect(20f, 746f, 194f, 74f), "Folder", () => { Directory.CreateDirectory(Folder); ToyPlayer.OpenFolder(Folder); });
            panel.Button(photosPage, new Rect(226f, 746f, 194f, 74f), "Delete", DeletePhoto, () => deleteUntil > 0f);

            clockPage = panel.Page("Clock Page");
            panel.Box(clockPage, new Rect(70f, 90f, 300f, 300f), Color.white, 150f);
            panel.Box(clockPage, new Rect(80f, 100f, 280f, 280f), new Color(0.13f, 0.14f, 0.17f), 140f);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * 30f * Mathf.Deg2Rad;
                panel.Box(clockPage, new Rect(217f + Mathf.Sin(angle) * 122f, 232f - Mathf.Cos(angle) * 122f, 6f, i % 3 == 0 ? 22f : 12f), Color.white, 3f, -i * 30f);
            }
            Transform Pointer(float length, float wide, Color color)
            {
                RectTransform pointer = (RectTransform)panel.Box(clockPage, new Rect(220f - wide * 0.5f, 240f - length, wide, length), color, wide * 0.5f).transform;
                pointer.pivot = new Vector2(0.5f, 0f);
                pointer.anchoredPosition = new Vector2(220f, -240f);
                return pointer;
            }
            hourHand = Pointer(72f, 10f, Color.white);
            minuteHand = Pointer(108f, 7f, Color.white);
            secondHand = Pointer(116f, 3f, red);
            clockTime = panel.Text(clockPage, new Rect(20f, 410f, Wide - 40f, 80f), "", 68f, color: Color.white);
            clockDate = panel.Text(clockPage, new Rect(20f, 488f, Wide - 40f, 40f), "", 26f, color: new Color(1f, 1f, 1f, 0.7f));
            watch = panel.Text(clockPage, new Rect(20f, 580f, Wide - 40f, 80f), "00:00.0", 64f, color: Color.white);
            panel.Button(clockPage, new Rect(20f, 680f, 194f, 80f), "Start / Stop", () =>
            {
                if (watchRuns)
                    watchKept += Time.realtimeSinceStartup - watchStart;
                watchStart = Time.realtimeSinceStartup;
                watchRuns = !watchRuns;
            }, () => watchRuns, 26f);
            panel.Button(clockPage, new Rect(226f, 680f, 194f, 80f), "Reset", () => { watchKept = 0f; watchStart = Time.realtimeSinceStartup; ToyPlayer.StyleText(watch, "00:00.0"); });

            musicPage = panel.Page("Music Page");
            panel.Box(musicPage, new Rect(60f, 90f, 320f, 320f), new Color(0.2f, 0.21f, 0.26f), 18f);
            cover = panel.Picture(musicPage, new Rect(70f, 100f, 300f, 300f), null);
            song = panel.Text(musicPage, new Rect(20f, 430f, Wide - 40f, 56f), "", 40f, color: Color.white);
            artist = panel.Text(musicPage, new Rect(20f, 486f, Wide - 40f, 44f), "", 28f, color: new Color(1f, 1f, 1f, 0.7f));
            panel.Box(musicPage, new Rect(40f, 552f, 360f, 10f), new Color(1f, 1f, 1f, 0.2f), 5f);
            progress = (RectTransform)panel.Box(musicPage, new Rect(40f, 552f, 360f, 10f), Color.white, 5f).transform;
            progress.pivot = new Vector2(0f, 0.5f);
            progress.anchoredPosition = new Vector2(40f, -557f);
            songTime = panel.Text(musicPage, new Rect(40f, 568f, 360f, 36f), "", 22f, color: new Color(1f, 1f, 1f, 0.7f));
            panel.Button(musicPage, new Rect(20f, 640f, 125f, 100f), "Back", () => ToyPlayer.Track(-1), height: 32f);
            playLabel = panel.Button(musicPage, new Rect(157f, 640f, 126f, 100f), "Play", () => ToyPlayer.Track(0), height: 32f);
            panel.Button(musicPage, new Rect(295f, 640f, 125f, 100f), "Next", () => ToyPlayer.Track(1), height: 32f);

            lightPage = panel.Page("Light Page");
            panel.Text(lightPage, new Rect(20f, 110f, Wide - 40f, 60f), "Flashlight", 44f, color: Color.white);
            panel.Button(lightPage, new Rect(95f, 300f, 250f, 250f), "On / Off", () => lamp.On = !lamp.On, () => lamp.On, 44f);

            Transform top = panel.Page("Top");
            barTime = panel.Text(top, new Rect(28f, 16f, 160f, 34f), "", 26f, TextAlignmentOptions.Left, Color.white);
            panel.Box(top, new Rect(372f, 22f, 36f, 20f), Color.white, 5f);
            panel.Box(top, new Rect(410f, 28f, 4f, 8f), Color.white, 2f);
            panel.Button(top, new Rect(110f, 838f, 220f, 60f), "Home", () => Open(home), height: 26f);
            shutterFlash = panel.Box(top, new Rect(0f, 0f, Wide, Tall), new Color(1f, 1f, 1f, 0f), 34f);

            foreach (Transform other in new[] { cameraPage, photosPage, clockPage, musicPage, lightPage })
                other.gameObject.SetActive(false);
            page = home;
        }

        private void Open(Transform next)
        {
            if (page == next)
                return;
            page.gameObject.SetActive(false);
            page = next;
            page.gameObject.SetActive(true);
            if (musicOpen && next != musicPage)
            {
                musicOpen = false;
                ToyPlayer.StopSong();
            }
            if (next == photosPage)
            {
                photos = Directory.Exists(Folder) ? new DirectoryInfo(Folder).GetFiles("*.jpg").OrderByDescending(file => file.LastWriteTimeUtc).Select(file => file.FullName).ToList() : new List<string>();
                ShowPhoto(0);
            }
            shownMinute = shownSecond = -1;
        }

        private void ShowTime()
        {
            if (watchRuns && page == clockPage)
            {
                float passed = watchKept + Time.realtimeSinceStartup - watchStart;
                watch.SetText("{0:00}:{1:00.0}", (int)(passed / 60f), passed % 60f);
            }
            Color white = shutterFlash.color;
            if (white.a > 0f)
                shutterFlash.color = new Color(1f, 1f, 1f, Mathf.Max(0f, white.a - Time.unscaledDeltaTime * 4f));

            DateTime now = DateTime.Now;
            if (now.Second == shownSecond)
                return;
            shownSecond = now.Second;
            if (page == clockPage)
            {
                hourHand.localRotation = Quaternion.Euler(0f, 0f, -(now.Hour % 12 + now.Minute / 60f) * 30f);
                minuteHand.localRotation = Quaternion.Euler(0f, 0f, -(now.Minute + now.Second / 60f) * 6f);
                secondHand.localRotation = Quaternion.Euler(0f, 0f, -now.Second * 6f);
            }
            if (now.Minute == shownMinute)
                return;
            shownMinute = now.Minute;
            string time = now.ToShortTimeString(), date = now.ToString("dddd, MMMM d");
            ToyPlayer.StyleText(barTime, time);
            ToyPlayer.StyleText(homeTime, time);
            ToyPlayer.StyleText(clockTime, time);
            ToyPlayer.StyleText(homeDate, date);
            ToyPlayer.StyleText(clockDate, date);
        }

        #endregion

        #region Camera

        private void PlaceLens()
        {
            lens.transform.localPosition = new Vector3(front ? 0f : 0.033f, front ? High * 0.47f : 0.086f, (front ? -1f : 1f) * (Thick * 0.5f + 0.008f));
            lens.transform.localRotation = Quaternion.Euler(0f, front ? 180f : 0f, 0f);
            lens.fieldOfView = front ? 74f : 62f;
            lens.nearClipPlane = 0.02f * ToyPlayer.Scale;
        }

        private void ShowCamera()
        {
            if (view == null)
            {
                view = new RenderTexture(360, 480, 24);
                lens = ToyPlayer.MakeCamera("iiMenu_PhoneCamera", transform, view);
                RawImage finder = panel.Picture(cameraPage, new Rect(20f, 70f, 400f, 533f), view);
                finder.name = "Finder";
            }
            Vector3 way = transform.position - ToyPlayer.Camera.position;
            if (Time.unscaledTime < viewAt || Vector3.Angle(ToyPlayer.Camera.forward, way) > 75f)
                return;
            viewAt = Time.unscaledTime + 1f / 24f;
            PlaceLens();
            lens.Render();
        }

        private void Shoot()
        {
            if (shooting || lens == null)
                return;
            shooting = true;
            bool lit = flash;
            Color white = Color.white;
            white.a = 0.9f;
            shutterFlash.color = white;
            ToyWorld.Play("shutter", transform.position, 0.8f, 1f);

            RenderTexture large = RenderTexture.GetTemporary(PhotoWidth, PhotoHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            PlaceLens();
            lens.targetTexture = large;
            lens.Render();
            lens.targetTexture = view;
            if (lit)
                ToyWorld.Light(lens.transform.position + lens.transform.forward * 0.3f, -lens.transform.forward, new Color(1f, 0.98f, 0.92f), 3f, 0.18f, true);
            string folder = Path.GetFullPath(Folder);
            AsyncGPUReadback.Request(large, 0, TextureFormat.RGBA32, request =>
            {
                RenderTexture.ReleaseTemporary(large);
                if (request.hasError)
                {
                    shooting = false;
                    ToyPlayer.Error("Could not take the photo.");
                    return;
                }
                byte[] pixels = request.GetData<byte>().ToArray();
                Task.Run(() => Save(pixels, PhotoWidth, PhotoHeight, lit, folder)).ContinueWith(saved =>
                {
                    shooting = false;
                    if (saved.IsFaulted)
                        Logs.LogError($"Could not save the phone photo: {saved.Exception?.GetBaseException().Message}");
                });
            });
        }

        public static string Save(byte[] pixels, int width, int height, bool lit, string folder)
        {
            if (lit)
                Brighten(pixels, width, height);
            for (int i = 3; i < pixels.Length; i += 4)
                pixels[i] = 255;
            byte[] encoded = ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)width, (uint)height, 0, 92);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"Phone {DateTime.Now:yyyy-MM-dd HH-mm-ss-fff}.jpg");
            File.WriteAllBytes(path, encoded);
            return path;
        }

        // The maps do not react to a real light, so the flash is added to the picture. Strongest in the middle, like a small phone flash.
        private static void Brighten(byte[] pixels, int width, int height)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float dx = (x - width * 0.5f) / height, dy = (y - height * 0.5f) / height;
                    float gain = 1.12f + 0.85f * Mathf.Exp(-(dx * dx + dy * dy) * 5f);
                    int at = (y * width + x) * 4;
                    for (int c = 0; c < 3; c++)
                    {
                        float value = pixels[at + c] / 255f * gain;
                        pixels[at + c] = (byte)(255f * Mathf.Min(1f, value > 0.8f ? 0.8f + (value - 0.8f) * 0.35f : value));
                    }
                }
        }

        #endregion

        #region Photos

        private async void ShowPhoto(int index)
        {
            deleteUntil = 0f;
            int ticket = ++loading;
            if (photos.Count == 0)
            {
                photoIndex = 0;
                photo.enabled = false;
                ToyPlayer.StyleText(photoLabel, "No photos yet");
                return;
            }
            photoIndex = Mathf.Clamp(index, 0, photos.Count - 1);
            string path = photos[photoIndex];
            ToyPlayer.StyleText(photoLabel, $"{photoIndex + 1} of {photos.Count}");
            byte[] encoded = null;
            try { encoded = await Task.Run(() => File.ReadAllBytes(path)); }
            catch (Exception swallowed) { Logs.LogError($"Could not open the photo: {swallowed.Message}"); }
            if (this == null || phone != this || ticket != loading)
                return;
            if (photoTexture == null)
                photoTexture = new Texture2D(2, 2, TextureFormat.RGB24, true) { filterMode = FilterMode.Trilinear };
            photo.enabled = encoded != null && photoTexture.LoadImage(encoded, false);
            photo.texture = photoTexture;
            if (!photo.enabled)
            {
                ToyPlayer.StyleText(photoLabel, "Could not open this photo");
                return;
            }
            float fit = Mathf.Min(400f / photoTexture.width, 533f / photoTexture.height);
            photo.rectTransform.sizeDelta = new Vector2(photoTexture.width, photoTexture.height) * fit;
        }

        private void DeletePhoto()
        {
            if (photos.Count == 0)
                return;
            if (deleteUntil <= 0f)
            {
                deleteUntil = Time.unscaledTime + 3f;
                ToyPlayer.StyleText(photoLabel, "Press Delete again to delete it");
                return;
            }
            try { File.Delete(photos[photoIndex]); }
            catch (Exception exception)
            {
                ToyPlayer.Error($"Could not delete the photo: {exception.Message}");
                return;
            }
            photos.RemoveAt(photoIndex);
            ShowPhoto(photoIndex);
        }

        #endregion

        private void ShowMusic()
        {
            musicOpen = true;
            bool known = ToyPlayer.Song(out string title, out string by, out float at, out float length, out bool paused, out Texture picture);
            string now = known ? $"{title}\n{by}\n{paused}" : "none";
            cover.enabled = known && picture != null;
            cover.texture = picture;
            progress.sizeDelta = new Vector2(length > 0f ? 360f * Mathf.Clamp01(at / length) : 0f, 10f);
            if (known)
                songTime.SetText("{0}:{1:00} / {2}:{3:00}", (int)(at / 60f), (int)(at % 60f), (int)(length / 60f), (int)(length % 60f));
            if (now == shownSong)
                return;
            shownSong = now;
            ToyPlayer.StyleText(song, known ? $"<noparse>{title}</noparse>" : "Music");
            ToyPlayer.StyleText(artist, known ? $"<noparse>{by}</noparse>" : "Turn on Media Integration once to see the song");
            ToyPlayer.StyleText(playLabel, known ? paused ? "Play" : "Pause" : "Play / Pause");
            if (!known)
                ToyPlayer.StyleText(songTime, "");
        }
    }
}
