using System;
using UnityEngine;
using Valgo.AI;
using Valgo.InputSystem;

namespace Valgo.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class TacticalPlayerController : MonoBehaviour
    {
        [Header("Movement Speeds (128-Tick Kinematics)")]
        public float walkSpeed = 4.8f;
        public float sprintSpeed = 7.4f;
        public float tacSprintMultiplier = 1.32f;
        public float slideSpeed = 9.6f;
        public float crouchSpeed = 2.4f;
        public float acceleration = 28.0f;
        public float deceleration = 22.0f;
        public float maxAirAccel = 36.0f;

        [Header("Jump, Buffers & Physics")]
        public float jumpForce = 5.4f;
        public float gravity = 18.0f;
        public float jumpBufferWindow = 0.12f;
        public float coyoteTimeWindow = 0.10f;

        [Header("Slide, Dive & Wall-Run")]
        public float slideDuration = 0.85f;
        public float slideCooldown = 0.8f;
        public float slideCameraRoll = 3.5f;
        public float wallRunMaxTime = 1.1f;

        [Header("Tactical Leaning & Mounting")]
        public float leanAngle = 14.0f;
        public float leanOffset = 0.26f;
        public float leanSpeed = 9.0f;

        [Header("View & Camera")]
        public Camera playerCamera;
        public Transform cameraHolder;
        public float mouseSensitivity = 2.0f;
        public float bobFrequency = 8.5f;
        public float bobAmplitude = 0.045f;
        public float sprintShakeIntensity = 0.45f;
        public float slideShakeIntensity = 1.15f;

        [Header("Vitals")]
        public float maxHealth = 100f;
        public float health = 100f;
        public float maxArmor = 100f;
        public float armor = 100f;
        public bool hasHelmet = true;

        private CharacterController cc;
        private Vector3 horizontalVelocity;
        private float verticalVelocity;
        private float cameraPitch = 0f;
        private float cameraYaw = 0f;
        private float currentRoll = 0f;
        private float defaultCameraY = 1.6f;

        // Movement states
        private bool isSprinting, isTacSprinting, isCrouching, isSliding, isDiving, isWallRunning, isMounted;
        private float tacSprintStamina = 3.0f;
        private float lastSprintTapTime = -10f;
        private float slideTimer, slideCooldownTimer, slideElapsed;
        private float diveTimer, wallRunTimer, wallRunCooldown;
        private float jumpBufferTimer, coyoteTimer, taggingTimer, taggingMultiplier = 1f;
        private float bobTimer, currentLean, stepSoundTimer;
        private Vector3 slideDirection, wallNormal, mountForward;
        private bool jumpQueued, crouchQueued;

        public event Action OnSubTickJumpExecuted;
        public event Action<Vector3> OnDamagedFrom;

        private float prevBobSin = 0f;
        private Valgo.Weapons.WeaponAudioManager footAudio;

        public bool IsSprinting => isSprinting;
        public bool IsTacSprinting => isTacSprinting;
        public bool IsSliding => isSliding;
        public bool IsDiving => isDiving;
        public bool IsWallRunning => isWallRunning;
        public bool IsMounted => isMounted;
        public bool IsCrouching => isCrouching;
        public bool CanMountCover { get; private set; }
        public float CurrentLean => currentLean;
        public float CurrentSpeed => horizontalVelocity.magnitude;
        public float CameraPitch => cameraPitch;
        public float CameraYaw => cameraYaw;
        public bool IsGrounded => cc != null && cc.isGrounded;

        private void Awake()
        {
            Time.fixedDeltaTime = 1f / 128f; // 128-tick sub-tick deterministic physics loop
            Time.maximumDeltaTime = 0.05f;   // Cap physics catch-up to prevent frame-time spirals
            cc = GetComponent<CharacterController>();
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            if (cameraHolder == null && playerCamera != null) cameraHolder = playerCamera.transform;
            if (cameraHolder != null) defaultCameraY = cameraHolder.localPosition.y;
            cameraYaw = transform.eulerAngles.y;
        }

        private void Update()
        {
            HandleMouseLook();
            HandleLeanInput();

            // Buffer discrete inputs in Update for 128Hz FixedUpdate consumption
            if (InputBindingsManager.GetKeyDown(BOPAction.Jump))
            {
                jumpQueued = true;
                jumpBufferTimer = jumpBufferWindow;
                if (isMounted) isMounted = false;
            }
            if (InputBindingsManager.GetKeyDown(BOPAction.Crouch))
            {
                crouchQueued = true;
            }
            if (InputBindingsManager.GetKeyDown(BOPAction.Sprint))
            {
                if (Time.time - lastSprintTapTime <= 0.28f && tacSprintStamina > 0.3f)
                    isTacSprinting = true;
                lastSprintTapTime = Time.time;
            }
            if (InputBindingsManager.GetKeyUp(BOPAction.Sprint))
            {
                isTacSprinting = false;
            }

            // Cover Mounting detection & toggle
            CanMountCover = CheckCoverMountable(out Vector3 mDir);
            if (InputBindingsManager.GetKeyDown(BOPAction.MountWeapon))
            {
                if (isMounted) isMounted = false;
                else if (CanMountCover)
                {
                    isMounted = true;
                    mountForward = mDir;
                    horizontalVelocity = Vector3.zero;
                }
            }
        }

        public void TriggerSubTickJump()
        {
            jumpQueued = true;
            jumpBufferTimer = jumpBufferWindow;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (jumpBufferTimer > 0f) jumpBufferTimer -= dt;
            if (slideCooldownTimer > 0f) slideCooldownTimer -= dt;
            if (wallRunCooldown > 0f) wallRunCooldown -= dt;
            if (taggingTimer > 0f) taggingTimer -= dt;
            else taggingMultiplier = 1f;

            if (isMounted)
            {
                float ix = Input.GetAxisRaw("Horizontal");
                float iz = Input.GetAxisRaw("Vertical");
                if (Mathf.Abs(ix) > 0.2f || Mathf.Abs(iz) > 0.2f) isMounted = false;
                else { verticalVelocity = -1f; return; }
            }

            HandleMovementPhysics(dt);
            HandleSlideDiveAndCrouch(dt);

            jumpQueued = false;
            crouchQueued = false;
        }

        private void LateUpdate()
        {
            HandleCameraPose();
        }

        private void HandleLeanInput()
        {
            float targetLean = 0f;
            bool left = InputBindingsManager.GetKey(BOPAction.PeekLeft);
            bool right = InputBindingsManager.GetKey(BOPAction.PeekRight);
            if (left && !right) targetLean = -1f;
            else if (right && !left) targetLean = 1f;
            currentLean = Mathf.MoveTowards(currentLean, targetLean, Time.deltaTime * leanSpeed);
        }

        private void HandleMouseLook()
        {
            float mouseX = Input.GetAxisRaw("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxisRaw("Mouse Y") * mouseSensitivity;

            cameraYaw += mouseX;
            cameraPitch = Mathf.Clamp(cameraPitch - mouseY, -89f, 89f);
            transform.rotation = Quaternion.Euler(0f, cameraYaw, 0f);
        }

        private void HandleMovementPhysics(float dt)
        {
            float inputX = Input.GetAxisRaw("Horizontal");
            float inputZ = Input.GetAxisRaw("Vertical");
            Vector3 wishDir = (transform.right * inputX + transform.forward * inputZ);
            if (wishDir.sqrMagnitude > 1f) wishDir.Normalize();

            bool sprintHeld = InputBindingsManager.GetKey(BOPAction.Sprint);
            isSprinting = sprintHeld && inputZ > 0.1f && !isCrouching && !isSliding && !isDiving;

            if (isTacSprinting && isSprinting)
            {
                tacSprintStamina = Mathf.Max(0f, tacSprintStamina - dt);
                if (tacSprintStamina <= 0f) isTacSprinting = false;
            }
            else
            {
                tacSprintStamina = Mathf.Min(3.0f, tacSprintStamina + dt * 0.65f);
                if (!isSprinting) isTacSprinting = false;
            }

            float targetSpeed = walkSpeed;
            if (isSliding) targetSpeed = slideSpeed;
            else if (isTacSprinting && isSprinting) targetSpeed = sprintSpeed * tacSprintMultiplier;
            else if (isSprinting) targetSpeed = sprintSpeed;
            else if (isCrouching) targetSpeed = crouchSpeed;
            targetSpeed *= taggingMultiplier;

            if (cc.isGrounded)
            {
                coyoteTimer = coyoteTimeWindow;
                isWallRunning = false;

                if (isSliding)
                {
                    slideTimer -= dt;
                    slideElapsed += dt;
                    float slideT = Mathf.Clamp01(slideTimer / slideDuration);
                    horizontalVelocity = Vector3.Lerp(slideDirection * (walkSpeed * 0.85f), slideDirection * slideSpeed, slideT);

                    // Slope boost when sliding downhill
                    if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out RaycastHit gHit, 1.2f))
                    {
                        Vector3 slopeDown = Vector3.ProjectOnPlane(Vector3.down, gHit.normal);
                        if (slopeDown.y < -0.08f)
                        {
                            horizontalVelocity += new Vector3(slopeDown.x, 0f, slopeDown.z) * (16f * dt);
                            if (Vector3.Angle(Vector3.up, gHit.normal) > 8f) slideCooldownTimer = 0f;
                        }
                    }

                    if (slideTimer <= 0f)
                    {
                        isSliding = false;
                        isCrouching = InputBindingsManager.GetKey(BOPAction.Crouch) || Input.GetKey(KeyCode.C);
                    }
                }
                else if (isDiving)
                {
                    diveTimer -= dt;
                    horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, Vector3.zero, deceleration * 0.9f * dt);
                    if (diveTimer <= 0f) isDiving = false;
                }
                else
                {
                    // Counter-strafing braking friction (~60ms crisp stop when opposing current velocity)
                    if (wishDir.sqrMagnitude > 0.01f)
                    {
                        float oppose = Vector3.Dot(horizontalVelocity.normalized, wishDir);
                        if (horizontalVelocity.magnitude > 0.5f && oppose < -0.15f)
                        {
                            horizontalVelocity -= horizontalVelocity.normalized * (deceleration * 2.5f * dt);
                        }
                        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, wishDir * targetSpeed, acceleration * dt);
                    }
                    else
                    {
                        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, Vector3.zero, deceleration * dt);
                    }

                    if (isSprinting && horizontalVelocity.magnitude > walkSpeed)
                    {
                        stepSoundTimer -= dt;
                        if (stepSoundTimer <= 0f)
                        {
                            stepSoundTimer = 0.32f;
                            SoundEventBus.Broadcast(transform.position, 15f, SoundType.Footstep);
                        }
                    }
                }

                verticalVelocity = -2.0f;
            }
            else
            {
                coyoteTimer = Mathf.Max(0f, coyoteTimer - dt);

                // Check Wall-Run
                if (CheckWallRun(dt))
                {
                    verticalVelocity = Mathf.Max(verticalVelocity - gravity * 0.25f * dt, -1.8f);
                    if (jumpQueued)
                    {
                        // Wall-Kick ejection
                        isWallRunning = false;
                        wallRunCooldown = 0.35f;
                        horizontalVelocity += wallNormal * 6.5f;
                        verticalVelocity = 5.8f;
                        jumpBufferTimer = 0f;
                    }
                }
                else
                {
                    // Quake/Source AirAccelerate perpendicular air-strafing
                    if (wishDir.sqrMagnitude > 0.01f)
                    {
                        float vProj = Vector3.Dot(horizontalVelocity, wishDir);
                        float addSpeed = Mathf.Clamp(walkSpeed - vProj, 0f, maxAirAccel * dt);
                        horizontalVelocity += wishDir * addSpeed;
                    }
                    verticalVelocity -= gravity * dt;
                }
            }

            // Buffered / Coyote Jump + Slide-Hop Momentum Chaining
            if (jumpBufferTimer > 0f && coyoteTimer > 0f)
            {
                if (isSliding && slideElapsed <= 0.22f)
                {
                    horizontalVelocity = Vector3.ClampMagnitude(horizontalVelocity * 1.18f, sprintSpeed * 1.45f);
                    isSliding = false;
                }
                verticalVelocity = jumpForce;
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
                OnSubTickJumpExecuted?.Invoke();
            }

            Vector3 moveVec = (horizontalVelocity + Vector3.up * verticalVelocity) * dt;
            cc.Move(moveVec);
        }

        private bool CheckWallRun(float dt)
        {
            if (cc.isGrounded || wallRunCooldown > 0f || !InputBindingsManager.GetKey(BOPAction.Jump))
            {
                isWallRunning = false;
                return false;
            }

            Vector3 origin = transform.position + Vector3.up * 1.0f;
            bool hitWall = Physics.Raycast(origin, transform.right, out RaycastHit hitR, 0.78f, ~0, QueryTriggerInteraction.Ignore)
                        || Physics.Raycast(origin, -transform.right, out hitR, 0.78f, ~0, QueryTriggerInteraction.Ignore);

            if (hitWall && horizontalVelocity.magnitude > walkSpeed * 0.8f && wallRunTimer < wallRunMaxTime)
            {
                isWallRunning = true;
                wallNormal = hitR.normal;
                wallRunTimer += dt;
                return true;
            }
            isWallRunning = false;
            return false;
        }

        private void HandleSlideDiveAndCrouch(float dt)
        {
            bool crouchHeld = InputBindingsManager.GetKey(BOPAction.Crouch) || Input.GetKey(KeyCode.C);

            if (crouchQueued && isTacSprinting && isSprinting && !isDiving && cc.isGrounded)
            {
                // Dolphin Dive
                isDiving = true;
                diveTimer = 0.75f;
                horizontalVelocity = transform.forward * 9.5f;
                verticalVelocity = 3.8f;
            }
            else if (crouchQueued && isSprinting && !isSliding && slideCooldownTimer <= 0f && cc.isGrounded)
            {
                isSliding = true;
                slideTimer = slideDuration;
                slideElapsed = 0f;
                slideCooldownTimer = slideCooldown;
                slideDirection = (transform.forward * Mathf.Max(0.5f, Input.GetAxisRaw("Vertical")) + transform.right * Input.GetAxisRaw("Horizontal")).normalized;
                if (slideDirection.sqrMagnitude < 0.01f) slideDirection = transform.forward;
            }
            else if (!isSliding && !isDiving)
            {
                isCrouching = crouchHeld;
            }

            if (cc.isGrounded) wallRunTimer = 0f;

            // Duck-Boost: contract collider height upward from bottom when airborne crouching
            float targetHeight = isDiving ? 0.75f : ((isCrouching || isSliding) ? 1.15f : 1.85f);
            float prevHeight = cc.height;
            cc.height = Mathf.Lerp(cc.height, targetHeight, dt * 14f);
            if (!cc.isGrounded && isCrouching)
                cc.center = new Vector3(0f, 1.85f - cc.height * 0.5f, 0f);
            else
                cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
            _ = prevHeight;
        }

        private bool CheckCoverMountable(out Vector3 forwardDir)
        {
            forwardDir = transform.forward;
            Vector3 chest = transform.position + Vector3.up * 0.95f;
            Vector3 head = transform.position + Vector3.up * 1.55f;
            bool lowObstacle = Physics.Raycast(chest, transform.forward, 0.95f, ~0, QueryTriggerInteraction.Ignore)
                            && !Physics.Raycast(head, transform.forward, 0.95f, ~0, QueryTriggerInteraction.Ignore);
            bool cornerEdge = Physics.Raycast(chest, transform.right, 0.85f, ~0, QueryTriggerInteraction.Ignore)
                           || Physics.Raycast(chest, -transform.right, 0.85f, ~0, QueryTriggerInteraction.Ignore);
            return lowObstacle || cornerEdge;
        }

        private void HandleCameraPose()
        {
            if (cameraHolder == null) return;

            float leanMax = isMounted ? 20f : leanAngle;
            float slideRoll = isSliding ? -slideCameraRoll : 0f;
            float wallRoll = isWallRunning ? Vector3.Dot(wallNormal, transform.right) * 10f : 0f;
            float targetRoll = slideRoll + wallRoll + (currentLean * -leanMax);
            currentRoll = Mathf.Lerp(currentRoll, targetRoll, Time.deltaTime * 12f);

            float shakePitch = 0f, shakeRoll = 0f;
            if (isSliding || isDiving)
            {
                float t = Time.time * 24f;
                shakePitch = (Mathf.PerlinNoise(t, 1.3f) - 0.5f) * slideShakeIntensity;
                shakeRoll = (Mathf.PerlinNoise(2.7f, t) - 0.5f) * slideShakeIntensity * 1.4f;
            }
            else if (isSprinting && horizontalVelocity.magnitude > walkSpeed)
            {
                float t = Time.time * 16f;
                shakePitch = (Mathf.PerlinNoise(t, 4.1f) - 0.5f) * sprintShakeIntensity;
                shakeRoll = (Mathf.PerlinNoise(5.9f, t) - 0.5f) * sprintShakeIntensity;
            }
            cameraHolder.localRotation = Quaternion.Euler(cameraPitch + shakePitch, 0f, currentRoll + shakeRoll);

            float leanX = currentLean * leanOffset;
            float baseEyeY = isDiving ? 0.45f : ((isCrouching || isSliding) ? defaultCameraY * 0.62f : defaultCameraY);
            float currentY = cameraHolder.localPosition.y;

            if (cc.isGrounded && horizontalVelocity.magnitude > 0.5f && !isSliding && !isDiving)
            {
                float speedFactor = isTacSprinting ? 1.55f : (isSprinting ? 1.35f : 1.0f);
                bobTimer += Time.deltaTime * bobFrequency * speedFactor;
                float bobSin = Mathf.Sin(bobTimer);
                if (prevBobSin >= 0f && bobSin < 0f && !isCrouching)
                {
                    if (footAudio == null) footAudio = GetComponent<Valgo.Weapons.WeaponAudioManager>();
                    if (footAudio != null) footAudio.PlayFootstep();
                }
                prevBobSin = bobSin;
                float bobY = bobSin * bobAmplitude;
                float bobX = Mathf.Cos(bobTimer * 0.5f) * (bobAmplitude * 0.6f);
                cameraHolder.localPosition = new Vector3(leanX + bobX, Mathf.Lerp(currentY, baseEyeY + bobY, Time.deltaTime * 14f), 0f);
            }
            else
            {
                bobTimer = 0f;
                cameraHolder.localPosition = Vector3.Lerp(cameraHolder.localPosition, new Vector3(leanX, baseEyeY, 0f), Time.deltaTime * 14f);
            }
        }

        public void ApplyTagging(float speedMultiplier, float duration)
        {
            taggingMultiplier = Mathf.Min(taggingMultiplier, speedMultiplier);
            taggingTimer = Mathf.Max(taggingTimer, duration);
        }

        public void TakeDamage(float amount, float armorPenetration = 0.5f, bool isHeadshot = false, Vector3? attackerPos = null)
        {
            ApplyTagging(0.45f, 0.35f);
            if (attackerPos.HasValue) OnDamagedFrom?.Invoke(attackerPos.Value);
            if (armor > 0f && (!isHeadshot || hasHelmet))
            {
                float healthDmg = amount * armorPenetration;
                float armorCost = (amount - healthDmg) * 0.5f;
                armor = Mathf.Max(0f, armor - armorCost);
                health = Mathf.Max(0f, health - healthDmg);
            }
            else
            {
                health = Mathf.Max(0f, health - amount);
            }
        }
    }
}
