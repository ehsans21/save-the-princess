using UnityEngine;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  PrincessRenderer  –  draws the princess entirely in code.
    //  Uses GL immediate-mode lines + quads via OnPostRender,
    //  plus dynamically generated Meshes for filled shapes.
    //
    //  Body anatomy:
    //    Crown   – three triangle spikes above head
    //    Head    – circle (16-gon), skin-tone
    //    Eyes    – two white ovals with dark pupils
    //    Hair    – brown teardrop behind head
    //    Body    – small rectangle (torso)
    //    Dress   – wide trapezoid below torso
    //    Arms    – two thin rectangles, animated angle
    //    Feet    – two tiny rectangles
    //
    //  All sizes are in world-space units, relative to CELL_SIZE.
    // ============================================================
    [RequireComponent(typeof(PrincessController))]
    public class PrincessRenderer : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  Parts as child GameObjects with MeshFilter + MeshRenderer
        // ----------------------------------------------------------
        private GameObject _goHair, _goHead, _goCrown;
        private GameObject _goBody, _goDress;
        private GameObject _goArmL, _goArmR;
        private GameObject _goEyeL, _goEyeR;
        private GameObject _goPupilL, _goPupilR;
        private GameObject _goBrowL, _goBrowR;
        private GameObject _goFoot;

        // Death overlay quad (full screen black)
        private GameObject _goDeathOverlay;
        private MeshRenderer _deathMR;
        private Material     _deathMat;

        // ----------------------------------------------------------
        //  Controller reference
        // ----------------------------------------------------------
        private PrincessController _ctrl;

        // ----------------------------------------------------------
        //  Size constants (world units)
        // ----------------------------------------------------------
        private float CS => LevelManager.CELL_SIZE;
        private float HW   => CS * 0.22f;   // half head width
        private float HH   => CS * 0.24f;   // half head height
        private float TW   => CS * 0.12f;   // torso half-width
        private float TH   => CS * 0.15f;   // torso half-height
        private float DW   => CS * 0.22f;   // dress bottom half-width
        private float DH   => CS * 0.22f;   // dress height
        private float AW   => CS * 0.05f;   // arm half-width
        private float AL   => CS * 0.18f;   // arm length

        // Colour palette
        private static readonly Color COL_SKIN   = new Color(1.00f, 0.85f, 0.72f);
        private static readonly Color COL_HAIR   = new Color(0.40f, 0.25f, 0.12f);
        private static readonly Color COL_DRESS  = new Color(0.90f, 0.30f, 0.65f);
        private static readonly Color COL_CROWN  = new Color(1.00f, 0.80f, 0.10f);
        private static readonly Color COL_EYE    = Color.white;
        private static readonly Color COL_PUPIL  = new Color(0.15f, 0.10f, 0.05f);
        private static readonly Color COL_BROW   = new Color(0.30f, 0.18f, 0.08f);

        // ----------------------------------------------------------
        //  Awake – build all meshes
        // ----------------------------------------------------------
        private void Awake()
        {
            _ctrl = GetComponent<PrincessController>();
            BuildParts();
        }

        private void BuildParts()
        {
            // Y offsets from base (feet = 0)
            float feetY  = 0f;
            float dressY = feetY  + CS * 0.05f;
            float bodyY  = dressY + DH;
            float headY  = bodyY  + TH + HH;
            float crownY = headY  + HH;
            float hairY  = headY;

            _goFoot     = MakeRect("Foot",   CS * 0.14f, CS * 0.05f, new Vector3(0, feetY, 0),   COL_SKIN);
            _goDress    = MakeTrapezoid("Dress", TW, DW, DH, new Vector3(0, dressY, 0), COL_DRESS);
            _goBody     = MakeRect("Body",   TW * 2, TH * 2, new Vector3(0, bodyY, 0),   COL_DRESS);
            _goHair     = MakeEllipse("Hair", HW * 1.2f, HH * 1.4f, new Vector3(0, hairY, 0.01f), COL_HAIR);
            _goHead     = MakeEllipse("Head", HW, HH, new Vector3(0, headY, -0.01f), COL_SKIN);
            _goCrown    = MakeCrown("Crown", new Vector3(0, crownY - HH * 0.1f, -0.02f), COL_CROWN);
            _goArmL     = MakeRect("ArmL",   AW * 2, AL, new Vector3(-TW - AW, bodyY + TH * 0.3f, 0), COL_SKIN);
            _goArmR     = MakeRect("ArmR",   AW * 2, AL, new Vector3( TW + AW, bodyY + TH * 0.3f, 0), COL_SKIN);

            // Eyes
            float eyeXOff = HW * 0.38f;
            float eyeY    = headY + HH * 0.1f;
            _goEyeL  = MakeEllipse("EyeL",  HW * 0.22f, HH * 0.20f, new Vector3(-eyeXOff, eyeY, -0.02f), COL_EYE);
            _goEyeR  = MakeEllipse("EyeR",  HW * 0.22f, HH * 0.20f, new Vector3( eyeXOff, eyeY, -0.02f), COL_EYE);
            _goPupilL = MakeEllipse("PupilL", HW * 0.10f, HH * 0.11f, new Vector3(-eyeXOff, eyeY, -0.03f), COL_PUPIL);
            _goPupilR = MakeEllipse("PupilR", HW * 0.10f, HH * 0.11f, new Vector3( eyeXOff, eyeY, -0.03f), COL_PUPIL);
            _goBrowL  = MakeRect("BrowL",   HW * 0.30f, HH * 0.05f, new Vector3(-eyeXOff, eyeY + HH * 0.26f, -0.03f), COL_BROW);
            _goBrowR  = MakeRect("BrowR",   HW * 0.30f, HH * 0.05f, new Vector3( eyeXOff, eyeY + HH * 0.26f, -0.03f), COL_BROW);

            // Death overlay (full screen, starts transparent)
            _goDeathOverlay = new GameObject("DeathOverlay");
            _goDeathOverlay.transform.SetParent(transform);
            _goDeathOverlay.transform.localPosition = new Vector3(0, 0, -10f);
            MeshFilter mf = _goDeathOverlay.AddComponent<MeshFilter>();
            _deathMR = _goDeathOverlay.AddComponent<MeshRenderer>();
            _deathMat = new Material(Shader.Find("Sprites/Default"));
            _deathMat.color = new Color(0, 0, 0, 0);
            _deathMR.material = _deathMat;

            // Big quad covering viewport
            float ov = 10f;
            mf.mesh = BuildQuad(-ov, -ov, ov * 2, ov * 2);
            _goDeathOverlay.SetActive(false);
        }

        // ----------------------------------------------------------
        //  Update – animate parts each frame
        // ----------------------------------------------------------
        private void Update()
        {
            if (_ctrl == null) return;

            // Breathing: subtle Y scale on body + head
            float breathScale = 1f + Mathf.Sin(_ctrl.BreathPhase) * 0.015f;
            if (_goBody != null) _goBody.transform.localScale = new Vector3(1f, breathScale, 1f);

            // Scared shake
            float shakeX = _ctrl.ShakeOffset;
            foreach (var go in new[]{ _goHead, _goCrown, _goHair, _goBody, _goDress,
                                       _goArmL, _goArmR, _goEyeL, _goEyeR,
                                       _goPupilL, _goPupilR, _goBrowL, _goBrowR, _goFoot })
            {
                if (go == null) continue;
                Vector3 lp = go.transform.localPosition;
                go.transform.localPosition = new Vector3(
                    lp.x + shakeX,   // apply shake relative to base (resets next frame)
                    lp.y,
                    lp.z);
            }

            // Eye openness
            float eo = Mathf.Clamp(_ctrl.EyeOpenness, 0f, 1.5f);
            Vector3 eyeScale = new Vector3(1f, eo, 1f);
            if (_goEyeL) _goEyeL.transform.localScale = eyeScale;
            if (_goEyeR) _goEyeR.transform.localScale = eyeScale;

            // Brow raise
            float browOff = _ctrl.BrowRaise * HH * 0.08f;
            AdjustY(_goBrowL, browOff);
            AdjustY(_goBrowR, browOff);

            // Arm wave
            float armAngle = _ctrl.ArmWave * 60f;
            if (_goArmL) _goArmL.transform.localRotation = Quaternion.Euler(0, 0,  armAngle);
            if (_goArmR) _goArmR.transform.localRotation = Quaternion.Euler(0, 0, -armAngle);

            // Saved jump
            float jumpY = _ctrl.SavedJumpY;
            transform.localPosition = new Vector3(
                transform.localPosition.x, jumpY, transform.localPosition.z);

            // Death fade overlay
            if (_ctrl.CurrentState == PrincessController.PrincessState.Dead)
            {
                _goDeathOverlay?.SetActive(true);
                if (_deathMat != null)
                {
                    Color c = _deathMat.color;
                    c.a = _ctrl.DeathFade;
                    _deathMat.color = c;
                }
            }
            else
            {
                _goDeathOverlay?.SetActive(false);
            }
        }

        // ----------------------------------------------------------
        //  Mesh builder helpers
        // ----------------------------------------------------------

        private GameObject MakeRect(string name, float w, float h, Vector3 localPos, Color col)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform);
            go.transform.localPosition = localPos;
            AddMeshRenderer(go, BuildQuad(-w/2, -h/2, w, h), col);
            return go;
        }

        private GameObject MakeEllipse(string name, float rx, float ry,
                                        Vector3 localPos, Color col, int segs = 20)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform);
            go.transform.localPosition = localPos;

            var verts = new Vector3[segs + 1];
            var uvs   = new Vector2[segs + 1];
            verts[0] = Vector3.zero; uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry, 0f);
                uvs[i + 1]   = new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f);
            }

            var tris = new int[segs * 3];
            for (int i = 0; i < segs; i++)
            {
                tris[i * 3]     = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = (i + 1) % segs + 1;
            }

            Mesh mesh = new Mesh { vertices=verts, uv=uvs, triangles=tris };
            mesh.RecalculateNormals();
            AddMeshRenderer(go, mesh, col);
            return go;
        }

        private GameObject MakeTrapezoid(string name, float topW, float botW, float h,
                                          Vector3 localPos, Color col)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform);
            go.transform.localPosition = localPos;

            Vector3[] v = {
                new(-botW, 0,  0), new(botW,  0,  0),
                new( topW, h,  0), new(-topW, h,  0)
            };
            Vector2[] uv = { new(0,0), new(1,0), new(1,1), new(0,1) };
            int[]     t  = { 0,1,2,  0,2,3 };

            Mesh mesh = new Mesh { vertices=v, uv=uv, triangles=t };
            mesh.RecalculateNormals();
            AddMeshRenderer(go, mesh, col);
            return go;
        }

        private GameObject MakeCrown(string name, Vector3 localPos, Color col)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform);
            go.transform.localPosition = localPos;

            float cw = HW * 0.9f;
            float ch = HH * 0.55f;
            // Three spikes + base bar
            Vector3[] v = {
                // Base bar
                new(-cw, 0, 0), new(cw, 0, 0), new(cw, ch*0.3f, 0), new(-cw, ch*0.3f, 0),
                // Centre spike
                new(-cw*0.15f, ch*0.25f, 0), new(cw*0.15f, ch*0.25f, 0), new(0, ch, 0),
                // Left spike
                new(-cw, ch*0.25f, 0), new(-cw*0.55f, ch*0.25f, 0), new(-cw*0.75f, ch*0.75f, 0),
                // Right spike
                new(cw*0.55f, ch*0.25f, 0), new(cw, ch*0.25f, 0), new(cw*0.75f, ch*0.75f, 0),
            };
            int[] t = {
                0,1,2,  0,2,3,        // base
                4,5,6,                // centre spike
                7,8,9,                // left spike
                10,11,12              // right spike
            };
            Vector2[] uv = new Vector2[v.Length];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(v[i].x / cw * 0.5f + 0.5f, v[i].y / ch);

            Mesh mesh = new Mesh { vertices=v, uv=uv, triangles=t };
            mesh.RecalculateNormals();
            AddMeshRenderer(go, mesh, col);
            return go;
        }

        private Mesh BuildQuad(float x, float y, float w, float h)
        {
            Vector3[] v = {
                new(x,   y,   0), new(x+w, y,   0),
                new(x+w, y+h, 0), new(x,   y+h, 0)
            };
            int[] t = { 0,1,2,  0,2,3 };
            Vector2[] uv = { new(0,0), new(1,0), new(1,1), new(0,1) };
            Mesh m = new Mesh { vertices=v, uv=uv, triangles=t };
            m.RecalculateNormals();
            return m;
        }

        private void AddMeshRenderer(GameObject go, Mesh mesh, Color col)
        {
            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mf.mesh = mesh;
            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = col;
            mr.material = mat;
        }

        private void AdjustY(GameObject go, float deltaY)
        {
            if (go == null) return;
            Vector3 p = go.transform.localPosition;
            go.transform.localPosition = new Vector3(p.x, p.y + deltaY, p.z);
        }
    }
}
