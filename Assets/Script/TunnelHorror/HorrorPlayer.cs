using UnityEngine;

namespace LineFour.Horror
{
    internal enum PlayerMode { Cab, Inside, Tunnel }

    internal sealed class HorrorPlayer : System.IDisposable
    {
        const float StandHeight = 1.67f;
        readonly Camera camera;
        readonly Transform body;
        readonly CharacterController character;
        readonly Light flashlight;
        readonly HorrorInput input;
        readonly HorrorTrain train;
        float yaw, pitch, fallSpeed, eye = StandHeight, stepClock;
        Vector3 cabinFoot;
        bool lightOn;
        internal PlayerMode Mode { get; private set; } = PlayerMode.Cab;
        internal float Noise { get; private set; }
        internal bool Flashlight => lightOn && Mode != PlayerMode.Cab && Charge > 0;
        internal Vector3 Position => Mode == PlayerMode.Tunnel ? body.position : camera.transform.position;
        internal Vector3 InteriorPosition => cabinFoot;
        internal float TrainOffset => Mode == PlayerMode.Inside ? cabinFoot.z : 0;
        internal bool Crouching { get; private set; }
        internal bool Footstep { get; private set; }
        internal float Charge { get; private set; } = .78f;

        internal HorrorPlayer(Camera camera, HorrorInput input, HorrorTrain train)
        {
            this.camera = camera;
            this.input = input;
            this.train = train;
            body = new GameObject("Player collision").transform;
            body.SetParent(camera.transform.parent, false);
            body.gameObject.layer = HorrorLayers.Player;
            character = body.gameObject.AddComponent<CharacterController>();
            character.radius = .29f;
            character.height = 1.78f;
            character.center = Vector3.up * .89f;
            character.stepOffset = .23f;
            character.slopeLimit = 51;
            character.enabled = false;
            var lamp = new GameObject("Player flashlight", typeof(Light));
            lamp.transform.SetParent(camera.transform, false);
            lamp.transform.localPosition = new Vector3(.17f, -.13f, .06f);
            flashlight = lamp.GetComponent<Light>();
            flashlight.type = LightType.Spot;
            flashlight.range = 34;
            flashlight.spotAngle = 52;
            flashlight.innerSpotAngle = 22;
            flashlight.intensity = 4;
            flashlight.color = new Color(.82f, .9f, 1);
            flashlight.shadows = LightShadows.Soft;
            flashlight.enabled = false;
            Sit();
        }

        internal void Sit()
        {
            Mode = PlayerMode.Cab;
            character.enabled = false;
            yaw = pitch = 0;
            input.Mode(true);
            train.SetViewingCar(0, false);
        }

        internal void Stand()
        {
            Mode = PlayerMode.Inside;
            character.enabled = false;
            cabinFoot = new Vector3(0, HorrorTrain.FloorHeight, train.CabDoor - .45f);
            yaw = 180;
            pitch = 0;
            input.Mode(false);
        }

        internal void Board()
        {
            Stand();
            cabinFoot.z = HorrorTrain.ExitZ - .25f;
            yaw = 0;
        }

        internal void RestoreInterior(Vector3 location)
        {
            Stand();
            cabinFoot = new Vector3(Mathf.Clamp(location.x, -.46f, .46f), HorrorTrain.FloorHeight,
                Mathf.Clamp(location.z, train.Back, train.CabDoor - .20f));
            yaw = 0;
        }

        internal void Leave(Vector3 at, Quaternion forward)
        {
            Mode = PlayerMode.Tunnel;
            character.enabled = false;
            body.SetPositionAndRotation(at, forward);
            character.enabled = true;
            yaw = (forward * Quaternion.Euler(0, 92, 0)).eulerAngles.y;
            pitch = 0;
            fallSpeed = 0;
            train.SetViewingCar(0, false);
            input.Mode(false);
        }

        internal void SetCharge(float value) => Charge = Mathf.Clamp01(value);

        internal void Animate(float dt, bool allowFlashlight)
        {
            Footstep = false;
            Noise = 0;
            if (Mode == PlayerMode.Cab)
            {
                if (MouseOrbit())
                {
                    Vector2 motion = input.CabLook.ReadValue<Vector2>() * .095f;
                    yaw = Mathf.Clamp(yaw + motion.x, -108, 108);
                    pitch = Mathf.Clamp(pitch - motion.y, -65, 65);
                }
                var pose = train.CabinPose(train.CabEye);
                SetCamera(pose.position, pose.rotation * Quaternion.Euler(pitch + 5, yaw, 0));
            }
            else
            {
                Vector2 turn = input.Look.ReadValue<Vector2>() * .091f;
                yaw = Mathf.Repeat(yaw + turn.x + 180, 360) - 180;
                pitch = Mathf.Clamp(pitch - turn.y, -81, 81);
                Crouching = input.Crouch.IsPressed();
                bool running = !Crouching && input.Run.IsPressed();
                eye = Mathf.MoveTowards(eye, Crouching ? 1.11f : StandHeight, dt * 3);
                Vector2 move = Vector2.ClampMagnitude(input.Move.ReadValue<Vector2>(), 1);
                Quaternion heading = Quaternion.Euler(0, yaw, 0);
                Vector3 motion = heading * new Vector3(move.x, 0, move.y);
                float speed = Crouching ? 1.4f : running ? 4.35f : 2.6f;
                Vector3 before = Mode == PlayerMode.Inside ? cabinFoot : body.position;
                if (Mode == PlayerMode.Inside)
                {
                    cabinFoot += motion * Mathf.Min(speed, 2.6f) * dt;
                    cabinFoot.z = Mathf.Clamp(cabinFoot.z, train.Back, train.CabDoor - .20f);
                    float joint = Mathf.Abs(Mathf.Repeat(-cabinFoot.z + .24f, 20.48f) - 10.24f);
                    float aisle = joint > 8.8f ? .32f : .48f;
                    cabinFoot.x = Mathf.Clamp(cabinFoot.x, -aisle, aisle);
                    var pose = train.CabinPose(cabinFoot + Vector3.up * eye);
                    SetCamera(pose.position, pose.rotation * Quaternion.Euler(pitch, yaw, 0));
                    train.SetViewingCar(cabinFoot.z, true);
                }
                else
                {
                    character.height = eye + .11f;
                    character.center = Vector3.up * (character.height * .5f);
                    fallSpeed = character.isGrounded ? -2f : Mathf.Max(-22, fallSpeed - 18 * dt);
                    character.Move((motion * speed + Vector3.up * fallSpeed) * dt);
                    SetCamera(body.position + Vector3.up * eye, Quaternion.Euler(pitch, yaw, 0));
                }
                Vector3 displacement = (Mode == PlayerMode.Inside ? cabinFoot : body.position) - before;
                displacement.y = 0;
                if (move.sqrMagnitude > .05f && displacement.sqrMagnitude > .000004f)
                {
                    Noise = Crouching ? .17f : running ? 1 : .43f;
                    stepClock -= dt;
                    if (stepClock <= 0) { Footstep = true; stepClock = Crouching ? .64f : running ? .31f : .44f; }
                }
                if (input.Lamp.WasPressedThisFrame() && allowFlashlight) lightOn = !lightOn;
            }
            if (Flashlight) Charge = Mathf.Max(0, Charge - dt / 400f);
            flashlight.enabled = Flashlight;
            flashlight.intensity = Mathf.Lerp(2.5f, 4f, Charge);
        }

        public void Dispose()
        {
            if (body) Object.Destroy(body.gameObject);
            if (flashlight) Object.Destroy(flashlight.gameObject);
        }

        private static bool MouseOrbit() => UnityEngine.InputSystem.Mouse.current?.rightButton.isPressed == true;
        void SetCamera(Vector3 position, Quaternion rotation) => camera.transform.SetPositionAndRotation(position, rotation);
    }
}

