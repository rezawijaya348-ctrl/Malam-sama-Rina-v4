using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace MRezStudio.EditorTools
{
    /// <summary>
    /// Membangun scene Game dari house.glb ASLI. Semua objek penting (pintu, gembok, laci) dicari dari
    /// material/geometri model dan tidak memakai koordinat hard-code, sehingga tidak bergantung pada
    /// konvensi sumbu importer. Jika sesuatu tidak ditemukan, build dihentikan dengan pesan jelas.
    /// </summary>
    public static class GameSceneBuilder
    {
        const float RinaTargetHeight = 1.45f;   // tinggi Rina dalam meter (model asli ±1.0 satuan); ubah di sini jika perlu

        static List<Renderer> rends;
        static Bounds floorB;
        static Vector3 floorCenter;
        static float floorY;

        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupEnvironment();

            // ---------- rumah ----------
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/house.glb");
            if (asset == null) throw new Exception("house.glb gagal diimpor. Pastikan paket com.unity.cloud.gltfast ter-resolve.");
            var house = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(house, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            house.name = "House";
            rends = house.GetComponentsInChildren<Renderer>(true).ToList();

            var floorR = rends.Where(r => r.name == "Lantai").OrderBy(r => r.bounds.center.y).FirstOrDefault();
            if (floorR == null) throw new Exception("Renderer 'Lantai' tidak ditemukan di house.glb");
            floorB = floorR.bounds; floorCenter = floorB.center; floorY = floorB.max.y;

            var doorR = rends.FirstOrDefault(r => HasMat(r, n => n == "UnnamedMaterial31"));
            if (doorR == null) throw new Exception("Daun pintu utama (material UnnamedMaterial31) tidak ditemukan");
            var padRends = rends.Where(r => HasMat(r, n => n.StartsWith("PadlockBody"))).ToList();
            if (padRends.Count != 4) throw new Exception("Diharapkan 4 gembok (material PadlockBody*), ditemukan " + padRends.Count);

            // ---------- orientasi pintu ----------
            Bounds db = doorR.bounds;
            bool normalIsZ = db.extents.z < db.extents.x;
            Vector3 normalAxis = normalIsZ ? Vector3.forward : Vector3.right;
            Vector3 tangent = normalIsZ ? Vector3.right : Vector3.forward;
            float half = normalIsZ ? db.extents.x : db.extents.z;
            Vector3 inward = normalAxis * Mathf.Sign(Vector3.Dot(floorCenter - db.center, normalAxis));
            Vector3 outward = -inward;
            Vector3 doorCenter = new Vector3(db.center.x, floorY, db.center.z);

            // ---------- collider dasar rumah (semua kecuali laci/gembok/pintu/dekorasi luar) ----------
            var drawerInfo = FindDrawers(house, out var cabinetOther);
            var skip = new HashSet<Renderer>(cabinetOther); foreach (var d in drawerInfo) foreach (var p in d.parts) skip.Add(p);
            foreach (var p in padRends) skip.Add(p);
            skip.Add(doorR);
            foreach (var r in rends)
            {
                if (skip.Contains(r)) continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                if (r.name.StartsWith("Pohon") || r.name.StartsWith("Semak")) { Ignore(r); continue; }
                if (r.name == "Tanah_Taman" || r.name.StartsWith("Lantai ")) Ignore(r);   // taman & plafon tidak masuk NavMesh
                var mc = r.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh;
            }
            foreach (var r in cabinetOther) AddBox(r);

            // ---------- laci asli ----------
            var drawersRoot = new GameObject("Drawers").transform;
            int unit = 0; var unitIds = new Dictionary<int, int>();
            var drawerComps = new List<DrawerInteractable>();
            foreach (var d in drawerInfo)
            {
                if (!unitIds.ContainsKey(d.cluster)) unitIds[d.cluster] = unit++;
                var g = new GameObject("Drawer_" + unitIds[d.cluster] + "_" + d.level);
                g.transform.SetParent(drawersRoot, false);
                g.transform.position = d.bounds.center;
                foreach (var p in d.parts) { p.transform.SetParent(g.transform, true); AddBox(p); }
                var di = g.AddComponent<DrawerInteractable>();
                di.unitId = unitIds[d.cluster];
                bool alongX = d.bounds.size.x > d.bounds.size.z;
                Vector3 axis = alongX ? Vector3.right : Vector3.forward;
                float longLen = alongX ? d.bounds.size.x : d.bounds.size.z;
                di.openDirWorld = axis * Mathf.Sign(Vector3.Dot(floorCenter - d.bounds.center, axis) + 0.0001f);
                di.openDistance = Mathf.Min(0.45f, longLen * 0.6f);
                Vector3 keyWorld = new Vector3(d.bounds.center.x, d.bounds.min.y + 0.05f, d.bounds.center.z);
                di.keyLocalPos = g.transform.InverseTransformPoint(keyWorld);
                di.keyScale = Mathf.Min(1f, 0.7f * Mathf.Min(d.bounds.size.x, d.bounds.size.z) / 0.22f);
                di.accessWorldPoint = new Vector3(d.bounds.center.x, floorY, d.bounds.center.z) + di.openDirWorld.normalized * (longLen * 0.5f + 0.6f);
                drawerComps.Add(di);
            }
            Debug.Log("[GameSceneBuilder] Laci asli ditemukan: " + drawerComps.Count);
            if (drawerComps.Count < 4) throw new Exception("Laci asli kurang dari 4 (" + drawerComps.Count + ")");

            // ---------- pintu utama + gembok ----------
            Vector3 hinge = db.center - tangent * half; hinge.y = floorY;
            var doorPivot = new GameObject("MainDoor");
            doorPivot.transform.position = hinge;
            doorR.transform.SetParent(doorPivot.transform, true);
            var doorCol = doorR.gameObject.AddComponent<MeshCollider>(); doorCol.sharedMesh = doorR.GetComponent<MeshFilter>().sharedMesh;
            var barrierGO = new GameObject("ExitBarrier");
            barrierGO.transform.position = doorCenter + outward * 0.5f + Vector3.up * 1.2f;
            var barrier = barrierGO.AddComponent<BoxCollider>();
            barrier.size = normalIsZ ? new Vector3(half * 2f + 0.3f, 2.4f, 0.5f) : new Vector3(0.5f, 2.4f, half * 2f + 0.3f);

            var door = doorPivot.AddComponent<MainDoor>();
            door.outwardDir = outward; door.doorCenter = doorCenter;
            door.blockers = new Collider[] { barrier };    // collider pintu tetap, pintu berputar; pembatas dinonaktifkan saat terbuka
            var padComps = new List<PadlockInteractable>(); var seen = new HashSet<KeyColor>();
            foreach (var pr in padRends)
            {
                KeyColor kc; Color baseCol = GetColor(pr.sharedMaterial);
                if (!KeyColorUtil.TryClassify(pr.sharedMaterial.name, baseCol, out kc)) throw new Exception("Warna gembok tidak dikenali: " + pr.sharedMaterial.name);
                if (!seen.Add(kc)) throw new Exception("Warna gembok ganda: " + kc);
                var mf = pr.GetComponent<MeshFilter>();
                var bc = pr.gameObject.AddComponent<BoxCollider>();
                bc.center = mf.sharedMesh.bounds.center; bc.size = mf.sharedMesh.bounds.size * 1.5f;
                var pl = pr.gameObject.AddComponent<PadlockInteractable>(); pl.color = kc; pl.door = door;
                pr.gameObject.name = "Padlock_" + kc;
                padComps.Add(pl);
            }
            door.padlocks = padComps.ToArray();
            // collider daun pintu ikut dinonaktifkan setelah pintu terbuka penuh? Tidak: daun ikut berputar keluar.

            // ---------- safe zone ----------
            Vector3 szCenter = doorCenter + inward * 0.9f + Vector3.up * 1.25f;
            Vector3 szSize = normalIsZ ? new Vector3(half * 2f + 0.6f, 2.5f, 1.8f) : new Vector3(1.8f, 2.5f, half * 2f + 0.6f);
            var szGO = new GameObject("SafeZone"); szGO.transform.position = szCenter;
            var sz = szGO.AddComponent<SafeZone>(); sz.bounds = new Bounds(szCenter, szSize);
            var vol = szGO.AddComponent<NavMeshModifierVolume>(); vol.size = szSize; vol.center = Vector3.zero; vol.area = 1;   // Not Walkable
            var spawn = new GameObject("PlayerSpawn");
            spawn.transform.position = doorCenter + inward * 0.85f + Vector3.up * 0.05f;
            spawn.transform.rotation = Quaternion.LookRotation(inward);

            // ---------- lemari tempat sembunyi ----------
            Physics.SyncTransforms();
            PlaceWardrobes(sz.bounds, doorCenter, 3);

            // ---------- NavMesh (dibake SEBELUM pemain/Rina dibuat) ----------
            var navGO = new GameObject("NavMesh");
            var surface = navGO.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All; surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~0; surface.defaultArea = 0;
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            string navPath = ProjectBuilder.ScenesDir + "Game_NavMesh.asset";
            if (File.Exists(navPath)) AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);
            NavMeshHit nh;
            if (!NavMesh.SamplePosition(spawn.transform.position, out nh, 1.5f, NavMesh.AllAreas))
                throw new Exception("NavMesh tidak ada di titik spawn. Bake gagal / radius agent terlalu besar.");

            // ---------- lampu interior ----------
            for (float x = floorB.min.x + 2.5f; x < floorB.max.x; x += 5f)
                for (float z = floorB.min.z + 2.5f; z < floorB.max.z; z += 4.5f)
                {
                    var l = new GameObject("RoomLight").AddComponent<Light>();
                    l.transform.position = new Vector3(x, floorY + 2.2f, z);
                    l.type = LightType.Point; l.range = 6.5f; l.intensity = 0.55f; l.color = new Color(1f, 0.82f, 0.6f); l.shadows = LightShadows.None;
                }

            // ---------- pemain ----------
            var player = BuildPlayer(spawn.transform);

            // ---------- Rina ----------
            var rina = BuildRina(player.GetComponent<PlayerController>(), nh.position);

            // ---------- HUD ----------
            UIFactory.EnsureEventSystem();
            var hud = BuildHUD();

            // ---------- manager ----------
            var gmGO = new GameObject("GameManager");
            var gm = gmGO.AddComponent<GameManager>();
            gm.player = player.GetComponent<PlayerController>(); gm.rina = rina; gm.spawnPoint = spawn.transform; gm.door = door;
            gm.houseBounds = floorB;

            EditorSceneManager.SaveScene(scene, ProjectBuilder.ScenesDir + "Game.unity");
            Debug.Log("[GameSceneBuilder] Scene Game disimpan.");
        }

        // ================================================================== lingkungan
        static void SetupEnvironment()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.13f, 0.14f, 0.20f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.035f, 0.05f); RenderSettings.fogDensity = 0.035f;
            RenderSettings.skybox = null;
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional; moon.color = new Color(0.45f, 0.55f, 0.85f); moon.intensity = 0.45f;
            moon.shadows = LightShadows.None; moon.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        // ================================================================== helpers
        static bool HasMat(Renderer r, Func<string, bool> f)
        {
            foreach (var m in r.sharedMaterials) if (m != null && f(m.name)) return true;
            return false;
        }

        static Color GetColor(Material m)
        {
            foreach (var p in new[] { "baseColorFactor", "_BaseColorFactor", "_BaseColor", "_Color" })
                if (m.HasProperty(p)) return m.GetColor(p);
            return Color.white;
        }

        static void Ignore(Renderer r)
        {
            var mod = r.gameObject.GetComponent<NavMeshModifier>() ?? r.gameObject.AddComponent<NavMeshModifier>();
            mod.ignoreFromBuild = true;
        }

        static void AddBox(Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) return;
            if (r.GetComponent<Collider>() != null) return;
            var bc = r.gameObject.AddComponent<BoxCollider>();
            bc.center = mf.sharedMesh.bounds.center; bc.size = mf.sharedMesh.bounds.size;
        }

        // ================================================================== laci
        class DrawerData { public int cluster, level; public List<Renderer> parts; public Bounds bounds; }

        static List<DrawerData> FindDrawers(GameObject house, out List<Renderer> cabinetOther)
        {
            var parts = rends.Where(r => r.name.StartsWith("Kubus") && r.GetComponent<MeshFilter>() != null && MaxC(r.bounds.size) < 3f).ToList();
            int n = parts.Count; var par = Enumerable.Range(0, n).ToArray();
            Func<int, int> find = null; find = x => par[x] == x ? x : (par[x] = find(par[x]));
            for (int a = 0; a < n; a++)
                for (int b = a + 1; b < n; b++)
                {
                    var A = parts[a].bounds; A.Expand(0.1f);
                    if (A.Intersects(parts[b].bounds)) par[find(a)] = find(b);
                }
            var clusters = Enumerable.Range(0, n).GroupBy(find).ToList();
            var result = new List<DrawerData>(); var used = new HashSet<Renderer>();
            int cid = 0;
            foreach (var cl in clusters)
            {
                var members = cl.Select(i => parts[i]).ToList();
                var walls = members.Where(r => r.bounds.size.y >= 0.12f && r.bounds.size.y <= 0.5f).OrderBy(r => r.bounds.min.y).ToList();
                var groups = new List<List<Renderer>>();
                foreach (var w in walls)
                {
                    if (groups.Count > 0 && Mathf.Abs(w.bounds.min.y - groups[groups.Count - 1][0].bounds.min.y) < 0.04f) groups[groups.Count - 1].Add(w);
                    else groups.Add(new List<Renderer> { w });
                }
                int level = 0;
                foreach (var g in groups)
                {
                    var bb = g[0].bounds; foreach (var r in g) bb.Encapsulate(r.bounds);
                    var bottoms = members.Where(r => !walls.Contains(r) && r.bounds.size.y < 0.05f
                        && r.bounds.min.x >= bb.min.x - 0.03f && r.bounds.max.x <= bb.max.x + 0.03f
                        && r.bounds.min.z >= bb.min.z - 0.03f && r.bounds.max.z <= bb.max.z + 0.03f
                        && Mathf.Abs(r.bounds.min.y - bb.min.y) < 0.06f).ToList();
                    var all = g.Concat(bottoms).ToList();
                    var full = all[0].bounds; foreach (var r in all) full.Encapsulate(r.bounds);
                    foreach (var r in all) used.Add(r);
                    result.Add(new DrawerData { cluster = cid, level = level++, parts = all, bounds = full });
                }
                cid++;
            }
            cabinetOther = parts.Where(p => !used.Contains(p)).ToList();
            return result;
        }

        static float MaxC(Vector3 v) { return Mathf.Max(v.x, Mathf.Max(v.y, v.z)); }

        // ================================================================== lemari
        static void PlaceWardrobes(Bounds safe, Vector3 doorCenter, int count)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/lemari.glb");
            if (asset == null) { Debug.LogWarning("lemari.glb tidak ada; fitur bersembunyi dilewati."); return; }
            var rng = new System.Random(11);
            var placed = new List<Vector3>();
            var dirs = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            bool oldBack = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
            var s2 = safe; s2.Expand(new Vector3(3f, 0f, 3f));
            for (int tries = 0; tries < 6000 && placed.Count < count; tries++)
            {
                Vector3 p = new Vector3(Mathf.Lerp(floorB.min.x, floorB.max.x, (float)rng.NextDouble()), floorY + 1f, Mathf.Lerp(floorB.min.z, floorB.max.z, (float)rng.NextDouble()));
                RaycastHit hit; Vector3 dir = Vector3.zero; float best = 99f; RaycastHit bestHit = default(RaycastHit);
                foreach (var d in dirs)
                    if (Physics.Raycast(p, d, out hit, 1.3f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.name.StartsWith("Dinding") && hit.distance < best)
                    { best = hit.distance; dir = d; bestHit = hit; }
                if (dir == Vector3.zero) continue;
                Vector3 n = -dir;
                Vector3 center = bestHit.point + n * 0.485f; center.y = floorY;
                var rot = Quaternion.LookRotation(n);
                if (Physics.CheckBox(center + Vector3.up * 1.05f, new Vector3(0.52f, 1.0f, 0.43f), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckBox(center + n * 0.95f + Vector3.up * 1.0f, new Vector3(0.55f, 0.9f, 0.4f), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (s2.Contains(new Vector3(center.x, s2.center.y, center.z))) continue;
                if (Vector3.Distance(center, doorCenter) < 4f) continue;
                if (placed.Any(q => Vector3.Distance(q, center) < 6f)) continue;
                if (!floorB.Contains(new Vector3(center.x, floorB.center.y, center.z))) continue;

                placed.Add(center);
                var root = new GameObject("Wardrobe_" + placed.Count);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.transform.SetParent(root.transform, false);
                var mr = model.GetComponentsInChildren<Renderer>(); var b = mr[0].bounds; foreach (var r in mr) b.Encapsulate(r.bounds);
                model.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
                root.transform.SetPositionAndRotation(center, rot);
                var bc = root.AddComponent<BoxCollider>(); bc.center = new Vector3(0, b.size.y * 0.5f, 0); bc.size = b.size;
                var hp = new GameObject("HidePoint").transform; hp.SetParent(root.transform, false); hp.localPosition = new Vector3(0, 1.6f, 0.12f);
                var ep = new GameObject("ExitPoint").transform; ep.SetParent(root.transform, false); ep.localPosition = new Vector3(0, 0.02f, b.size.z * 0.5f + 0.5f);
                var hs = root.AddComponent<HideSpot>(); hs.hidePoint = hp; hs.exitPoint = ep;
                Physics.SyncTransforms();
            }
            Physics.queriesHitBackfaces = oldBack;
            Debug.Log("[GameSceneBuilder] Lemari tempat sembunyi: " + placed.Count);
        }

        // ================================================================== pemain
        static GameObject BuildPlayer(Transform spawn)
        {
            var p = new GameObject("Player"); p.tag = "Player";
            p.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            p.AddComponent<CharacterController>();
            var pc = p.AddComponent<PlayerController>();
            p.AddComponent<PlayerInteraction>();

            var camGO = new GameObject("Camera", typeof(Camera), typeof(AudioListener));
            camGO.tag = "MainCamera"; camGO.transform.SetParent(p.transform, false); camGO.transform.localPosition = new Vector3(0, 1.6f, 0);
            var cam = camGO.GetComponent<Camera>();
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.04f; cam.farClipPlane = 70f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.03f, 0.035f, 0.05f);
            pc.cam = cam;

            var fl = new GameObject("Flashlight").AddComponent<Light>();
            fl.transform.SetParent(camGO.transform, false);
            fl.type = LightType.Spot; fl.range = 16f; fl.spotAngle = 62f; fl.intensity = 2.2f; fl.color = new Color(1f, 0.95f, 0.8f); fl.shadows = LightShadows.None;
            fl.enabled = false; pc.flashlight = fl;

            var senter = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/senter.glb");
            if (senter != null)
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(senter);
                PrefabUtility.UnpackPrefabInstance(m, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                m.transform.SetParent(camGO.transform, false);
                m.transform.localPosition = new Vector3(0.24f, -0.22f, 0.45f); m.transform.localRotation = Quaternion.Euler(0, 0, 0);
                foreach (var c in m.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                foreach (var r in m.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                pc.flashlightModel = m;
            }
            return p;
        }

        // ================================================================== Rina
        static RinaAI BuildRina(PlayerController player, Vector3 pos)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Animations/Rina/Strut Walking.fbx");
            if (fbx == null) throw new Exception("Strut Walking.fbx (model Rina ter-rig) tidak ditemukan");
            var root = new GameObject("Rina");
            root.transform.position = pos;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "RinaModel";
            model.transform.SetParent(root.transform, false);

            var smr = model.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(s => s.sharedMesh != null ? s.sharedMesh.vertexCount : 0).FirstOrDefault();
            if (smr == null) throw new Exception("SkinnedMeshRenderer Rina tidak ditemukan di FBX");
            float h = smr.bounds.size.y; if (h < 0.001f) h = 1f;
            float scale = RinaTargetHeight / h;
            model.transform.localScale = Vector3.one * scale;
            Bounds sb = smr.bounds;
            model.transform.localPosition = new Vector3(0, -(sb.min.y - root.transform.position.y), 0);

            // material & tekstur ASLI dari rina.glb (mesh/UV identik dengan mesh di FBX: 77.324 vertex)
            var glbMat = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/rina.glb").OfType<Material>().FirstOrDefault();
            if (glbMat != null) { var ms = new Material[smr.sharedMaterials.Length]; for (int i = 0; i < ms.Length; i++) ms[i] = glbMat; smr.sharedMaterials = ms; }
            else Debug.LogWarning("Material rina.glb tidak ditemukan; memakai material dari FBX.");
            smr.shadowCastingMode = ShadowCastingMode.Off; smr.updateWhenOffscreen = false;

            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ProjectBuilder.ControllerPath);
            anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.28f; agent.height = RinaTargetHeight; agent.speed = 1.3f; agent.acceleration = 9f; agent.angularSpeed = 300f; agent.stoppingDistance = 0.15f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;

            var ra = root.AddComponent<RinaAnimation>(); ra.animator = anim;
            var ai = root.AddComponent<RinaAI>(); ai.playerCtl = player; ai.anim = ra; ai.headHeight = RinaTargetHeight * 0.85f;
            return ai;
        }

        // ================================================================== HUD
        static HUDController BuildHUD()
        {
            var cg = UIFactory.MakeCanvas("HUD", 10);
            var root = cg.transform;
            var hud = cg.AddComponent<HUDController>();

            // area kamera (paling belakang)
            var look = UIFactory.Img(root, "LookArea", null, new Color(0, 0, 0, 0), true); UIFactory.Stretch(look.rectTransform); look.gameObject.AddComponent<LookArea>();

            var safe = UIFactory.R("SafeArea", root); UIFactory.Stretch(safe); safe.gameObject.AddComponent<SafeAreaFitter>();

            // joystick
            var joyArea = UIFactory.Img(safe, "JoystickArea", null, new Color(0, 0, 0, 0), true);
            UIFactory.Place(joyArea.rectTransform, UIFactory.BL, UIFactory.BL, UIFactory.BL, Vector2.zero, new Vector2(760, 760));
            var joyBase = UIFactory.Img(joyArea.transform, "Base", UIFactory.Icon("joy_base"), Color.white);
            UIFactory.Place(joyBase.rectTransform, UIFactory.BL, UIFactory.BL, UIFactory.C, new Vector2(260, 260), new Vector2(300, 300));
            var knob = UIFactory.Img(joyBase.transform, "Knob", UIFactory.Icon("joy_knob"), Color.white);
            UIFactory.Place(knob.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, Vector2.zero, new Vector2(130, 130));
            var joy = joyArea.gameObject.AddComponent<VirtualJoystick>(); joy.baseRect = joyBase.rectTransform; joy.knob = knob.rectTransform; joy.radius = 110f;

            // tombol kanan
            UIFactory.Circle(safe, "BtnAction", UIFactory.BR, new Vector2(-120, 130), 230, "icon_action", "btn_action", TouchButton.Kind.Action);
            UIFactory.Circle(safe, "BtnJump", UIFactory.BR, new Vector2(-120, 400), 150, "icon_jump", "btn_jump", TouchButton.Kind.Jump);
            UIFactory.Circle(safe, "BtnRun", UIFactory.BR, new Vector2(-380, 140), 150, "icon_run", "btn_run", TouchButton.Kind.Run);
            UIFactory.Circle(safe, "BtnCrouch", UIFactory.BR, new Vector2(-380, 320), 150, "icon_crouch", "btn_crouch", TouchButton.Kind.Crouch);
            UIFactory.Circle(safe, "BtnFlash", UIFactory.BR, new Vector2(-570, 140), 130, "icon_flashlight", "btn_flashlight", TouchButton.Kind.Flashlight);
            UIFactory.Circle(safe, "BtnInventory", UIFactory.TR, new Vector2(-30, -30), 120, "icon_inventory", "btn_inventory", TouchButton.Kind.Inventory);
            UIFactory.Circle(safe, "BtnPause", UIFactory.TR, new Vector2(-170, -30), 120, "icon_pause", "btn_pause", TouchButton.Kind.Pause);
            // anchor/pivot tombol atas-kanan harus pivot kanan-atas
            foreach (var n in new[] { "BtnInventory", "BtnPause" }) { var rt = (RectTransform)safe.Find(n); rt.pivot = UIFactory.TR; rt.anchoredPosition = new Vector2(n == "BtnInventory" ? -30 : -170, -30); }
            foreach (var n in new[] { "BtnAction", "BtnJump", "BtnRun", "BtnCrouch", "BtnFlash" }) { var rt = (RectTransform)safe.Find(n); rt.pivot = new Vector2(0.5f, 0.5f); }

            // teks HUD kiri atas
            hud.livesText = UIFactory.Txt(safe, "Lives", "LIVES: 3", 52, TextAnchor.UpperLeft, new Color(1f, 0.3f, 0.3f));
            UIFactory.Place(hud.livesText.rectTransform, UIFactory.TL, UIFactory.TL, UIFactory.TL, new Vector2(30, -20), new Vector2(600, 70));
            hud.keysText = UIFactory.Txt(safe, "Keys", "", 34, TextAnchor.UpperLeft, Color.white);
            UIFactory.Place(hud.keysText.rectTransform, UIFactory.TL, UIFactory.TL, UIFactory.TL, new Vector2(30, -92), new Vector2(600, 44));
            hud.padlockText = UIFactory.Txt(safe, "Padlocks", "", 34, TextAnchor.UpperLeft, Color.white);
            UIFactory.Place(hud.padlockText.rectTransform, UIFactory.TL, UIFactory.TL, UIFactory.TL, new Vector2(30, -134), new Vector2(600, 44));
            hud.hudKeyIcons = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                var ic = UIFactory.Img(safe, "HudKey" + i, UIFactory.Icon("icon_key"), ((KeyColor)i).ToColor());
                UIFactory.Place(ic.rectTransform, UIFactory.TL, UIFactory.TL, UIFactory.TL, new Vector2(30 + i * 74, -182), new Vector2(66, 66));
                hud.hudKeyIcons[i] = ic;
            }
            hud.objectiveText = UIFactory.Txt(safe, "Objective", "", 34, TextAnchor.UpperCenter, new Color(1f, 0.92f, 0.7f));
            UIFactory.Place(hud.objectiveText.rectTransform, UIFactory.TC, UIFactory.TC, UIFactory.TC, new Vector2(0, -24), new Vector2(900, 90));

            // tengah layar
            var ch = UIFactory.Img(safe, "Crosshair", UIFactory.Icon("crosshair"), new Color(1, 1, 1, 0.8f)); UIFactory.Place(ch.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, Vector2.zero, new Vector2(26, 26));
            hud.promptText = UIFactory.Txt(safe, "Prompt", "", 50, TextAnchor.MiddleCenter, Color.white);
            UIFactory.Place(hud.promptText.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(0, -90), new Vector2(1300, 90));
            hud.toastText = UIFactory.Txt(safe, "Toast", "", 42, TextAnchor.MiddleCenter, Color.white);
            UIFactory.Place(hud.toastText.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(0, 200), new Vector2(1400, 80));

            // inventory
            var inv = UIFactory.Img(root, "Panel_Inventory", UIFactory.Icon("panel"), new Color(0.04f, 0.03f, 0.05f, 0.96f), true);
            UIFactory.Place(inv.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, Vector2.zero, new Vector2(1300, 760));
            var it = UIFactory.Txt(inv.transform, "Title", "", 56, TextAnchor.MiddleCenter, new Color(0.95f, 0.2f, 0.15f), "inv_title", true);
            UIFactory.Place(it.rectTransform, UIFactory.TC, UIFactory.TC, UIFactory.TC, new Vector2(0, -24), new Vector2(900, 80));
            hud.slots = new InvSlotUI[4];
            for (int i = 0; i < 4; i++)
            {
                var slot = UIFactory.Img(inv.transform, "Slot" + i, UIFactory.Icon("panel"), new Color(0.12f, 0.1f, 0.13f, 1f), true);
                UIFactory.Place(slot.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(-480 + i * 320, 30), new Vector2(290, 360));
                var btn = slot.gameObject.AddComponent<Button>(); btn.targetGraphic = slot;
                var icon = UIFactory.Img(slot.transform, "Icon", UIFactory.Icon("icon_key"), Color.white); UIFactory.Place(icon.rectTransform, UIFactory.TC, UIFactory.TC, UIFactory.TC, new Vector2(0, -20), new Vector2(170, 170));
                var nm = UIFactory.Txt(slot.transform, "Name", "", 32, TextAnchor.MiddleCenter, Color.white); UIFactory.Place(nm.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(0, -60), new Vector2(270, 50));
                var st = UIFactory.Txt(slot.transform, "Status", "", 26, TextAnchor.UpperCenter, new Color(0.85f, 0.85f, 0.85f)); UIFactory.Place(st.rectTransform, UIFactory.BC, UIFactory.BC, UIFactory.BC, new Vector2(0, 20), new Vector2(260, 110));
                hud.slots[i] = new InvSlotUI { button = btn, icon = icon, nameText = nm, statusText = st };
            }
            hud.invInfoText = UIFactory.Txt(inv.transform, "Info", "", 32, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.7f));
            UIFactory.Place(hud.invInfoText.rectTransform, UIFactory.BC, UIFactory.BC, UIFactory.BC, new Vector2(0, 130), new Vector2(1100, 70));
            hud.invCloseBtn = UIFactory.PanelButton(inv.transform, "BtnClose", "inv_close", UIFactory.BC, new Vector2(0, 30), new Vector2(340, 80));
            hud.inventoryPanel = inv.gameObject;

            // pause
            var pa = UIFactory.Img(root, "Panel_Pause", UIFactory.Icon("panel"), new Color(0.04f, 0.03f, 0.05f, 0.96f), true);
            UIFactory.Place(pa.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, Vector2.zero, new Vector2(760, 640));
            var pt = UIFactory.Txt(pa.transform, "Title", "", 56, TextAnchor.MiddleCenter, new Color(0.95f, 0.2f, 0.15f), "pause_title", true);
            UIFactory.Place(pt.rectTransform, UIFactory.TC, UIFactory.TC, UIFactory.TC, new Vector2(0, -30), new Vector2(700, 80));
            hud.resumeBtn = UIFactory.PanelButton(pa.transform, "BtnResume", "resume", UIFactory.TC, new Vector2(0, -150), new Vector2(560, 90));
            hud.pauseLangBtn = UIFactory.PanelButton(pa.transform, "BtnLang", "menu_language", UIFactory.TC, new Vector2(0, -270), new Vector2(560, 90));
            hud.pauseMenuBtn = UIFactory.PanelButton(pa.transform, "BtnMenu", "main_menu", UIFactory.TC, new Vector2(0, -390), new Vector2(560, 90));
            hud.pausePanel = pa.gameObject;

            // tertangkap
            var cp = UIFactory.Img(root, "Panel_Caught", null, Color.black, true); UIFactory.Stretch(cp.rectTransform);
            hud.caughtTitle = UIFactory.Txt(cp.transform, "Title", "", 90, TextAnchor.MiddleCenter, new Color(0.9f, 0.1f, 0.1f));
            UIFactory.Place(hud.caughtTitle.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(0, 60), new Vector2(1600, 140));
            hud.caughtSub = UIFactory.Txt(cp.transform, "Sub", "", 56, TextAnchor.MiddleCenter, Color.white);
            UIFactory.Place(hud.caughtSub.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(0, -60), new Vector2(1200, 90));
            hud.caughtPanel = cp.gameObject;

            // ending
            var ep = UIFactory.Img(root, "Panel_Ending", null, new Color(0, 0, 0, 1), true); UIFactory.Stretch(ep.rectTransform);
            hud.endingBg = ep;
            hud.endingGameOver = UIFactory.Txt(ep.transform, "Top", "", 52, TextAnchor.MiddleCenter, new Color(0.85f, 0.85f, 0.85f));
            UIFactory.Place(hud.endingGameOver.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(0, 230), new Vector2(1400, 80));
            hud.endingTitle = UIFactory.Txt(ep.transform, "Title", "", 130, TextAnchor.MiddleCenter, Color.red);
            UIFactory.Place(hud.endingTitle.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(0, 110), new Vector2(1700, 190));
            hud.endingSub = UIFactory.Txt(ep.transform, "Sub", "", 78, TextAnchor.MiddleCenter, Color.white);
            UIFactory.Place(hud.endingSub.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(0, -30), new Vector2(1700, 120));
            hud.retryBtn = UIFactory.PanelButton(ep.transform, "BtnRetry", "retry", UIFactory.C, new Vector2(-320, -230), new Vector2(560, 100));
            hud.menuBtn = UIFactory.PanelButton(ep.transform, "BtnMenu", "main_menu", UIFactory.C, new Vector2(320, -230), new Vector2(560, 100));
            hud.endingPanel = ep.gameObject;

            // fader paling atas
            var fd = UIFactory.Img(root, "Fader", null, Color.black); UIFactory.Stretch(fd.rectTransform);
            var fcg = fd.gameObject.AddComponent<CanvasGroup>(); fcg.alpha = 1f; fcg.blocksRaycasts = false; fcg.interactable = false;
            hud.fader = fcg;
            return hud;
        }
    }
}
