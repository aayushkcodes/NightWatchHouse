using UnityEngine;
using UnityEngine.InputSystem;

namespace NightWatch.Blackpine
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class BlackpineWalkthrough : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private Light flashlight;
        private CharacterController body;
        private BlackpineTarget target;
        private float pitch, verticalSpeed, noticeUntil;
        private string notice;
        private bool pointerMode;
        private GUIStyle prompt;

        public void Configure(Camera cameraView, Light lamp)
        {
            view = cameraView;
            flashlight = lamp;
        }

        private void Start()
        {
            body = GetComponent<CharacterController>();
            SetPointerMode(false);
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void SetPointerMode(bool enabled)
        {
            pointerMode = enabled;
            Cursor.lockState = enabled ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = enabled;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null) return;
            if (keyboard.tabKey.wasPressedThisFrame) SetPointerMode(!pointerMode);
            if (keyboard.escapeKey.wasPressedThisFrame) SetPointerMode(true);
            if (keyboard.fKey.wasPressedThisFrame) flashlight.enabled = !flashlight.enabled;

            if (!pointerMode)
            {
                Vector2 delta = mouse.delta.ReadValue() * .12f;
                transform.Rotate(0f, delta.x, 0f);
                pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
                view.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            float horizontal = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            float forward = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            Vector3 direction = Vector3.ClampMagnitude(transform.right * horizontal + transform.forward * forward, 1f);
            verticalSpeed = body.isGrounded ? -2f : Mathf.Max(-25f, verticalSpeed - 22f * Time.deltaTime);
            float speed = keyboard.leftShiftKey.isPressed ? 4.7f : 2.8f;
            body.Move((direction * speed + Vector3.up * verticalSpeed) * Time.deltaTime);

            Ray ray = pointerMode
                ? view.ScreenPointToRay(mouse.position.ReadValue())
                : view.ViewportPointToRay(new Vector3(.5f, .5f));
            target = FindTarget(ray);
            if (target != null && (keyboard.eKey.wasPressedThisFrame || mouse.leftButton.wasPressedThisFrame))
            {
                notice = target.Activate();
                noticeUntil = Time.unscaledTime + 3f;
            }
        }

        private BlackpineTarget FindTarget(Ray ray)
        {
            RaycastHit[] hits = Physics.RaycastAll(ray, 3.25f, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == body) continue;
                var interaction = hit.collider.GetComponentInParent<BlackpineTarget>();
                if (interaction == null && hit.collider.name.StartsWith("DOOR_", System.StringComparison.Ordinal))
                    interaction = hit.collider.GetComponentInChildren<BlackpineTarget>();
                if (interaction != null) return interaction;
                if (!hit.collider.isTrigger) return null;
            }
            return null;
        }

        private void OnGUI()
        {
            if (prompt == null)
            {
                prompt = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
                prompt.normal.textColor = new Color(1f, .91f, .72f);
            }

            GUI.Box(new Rect(16, 16, 440, 36), "WASD move    TAB pointer    E or click interact    F light", prompt);
            if (!pointerMode)
                GUI.Label(new Rect(Screen.width * .5f - 4, Screen.height * .5f - 10, 14, 22), "•");
            if (target != null)
                GUI.Box(new Rect(Screen.width * .5f - 180, Screen.height - 112, 360, 42), target.Prompt, prompt);
            if (Time.unscaledTime < noticeUntil)
                GUI.Box(new Rect(Screen.width * .5f - 220, Screen.height - 59, 440, 40), notice, prompt);
        }
    }
}