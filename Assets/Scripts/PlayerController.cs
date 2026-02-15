using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Spine;
using Spine.Unity;
using TMPro;
using UnityEngine.SceneManagement;

public class PlayerController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SkeletonAnimation skeletonAnimation;
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private BoxCollider2D bodyCollider;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 4f;

    [Header("Ground Check")]
    [SerializeField] private float groundCheckDistance = 0.2f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Jet")]
    [SerializeField] private float jumpVelocity = 6f;
    [SerializeField] private float advancedLiftSpeed = 4f;
    [SerializeField] private float dryerMaxHoldTime = 2f;

    [Header("Effects")]
    [SerializeField] private GameObject jetFxPrefab;
    [SerializeField] private GameObject upgradeFxPrefab;
    [SerializeField] private Transform jetFxAnchor;
    [SerializeField] private Transform upgradeFxAnchor;
    [SerializeField] private Vector3 jetFxOffset = new Vector3(0f, -0.5f, 0f);
    [SerializeField] private Vector3 advancedSideLeftOffset = new Vector3(-0.3f, 0f, 0f);
    [SerializeField] private Vector3 advancedSideRightOffset = new Vector3(0.3f, 0f, 0f);
    [SerializeField] private Vector3 upgradeFxOffset = Vector3.zero;
    [SerializeField] private float fxLifetime = 1f;

    [Header("Animation Names")]
    [SerializeField] private string animHeadOnly = "anim1";
    [SerializeField] private string animHeadBody = "anim2";
    [SerializeField] private string animHeadBodyDryer = "anim3";
    [SerializeField] private string anim2to1 = "2to1";
    [SerializeField] private string anim3to1 = "3to1";
    [SerializeField] private string anim3to2 = "3to2";

    [Header("Interaction Tags")]
    [SerializeField] private string bodyTag = "BodyPart";
    [SerializeField] private string dryerTag = "DryerPart";
    [SerializeField] private string exitTag = "Exit";

    [Header("UI Hints")]
    [SerializeField] private TextMeshProUGUI hintUi;
    [SerializeField] private float hintDuration = 2f;

    [Header("Scene")]
    [SerializeField] private string successSceneName = "Success";

    private FSM fsm;
    private StateType currentState;
    private IState headOnlyState;
    private IState headBodyState;
    private IState headBodyDryerState;
    private IState levelCompleteState;

    private bool nearBody;
    private bool nearDryer;
    private bool nearExit;
    [SerializeField] private GameObject bodyObj;
    [SerializeField] private GameObject dryerObj;
    private float dryerHoldTime;
    private float hintTimer;
    private string hintText;
    private bool hintPersistent;
    private bool isGrounded;
    private bool isAdvancedJetting;
    private GameObject activeAdvancedJetFx;
    private GameObject activeAdvancedJetFxLeft;
    private GameObject activeAdvancedJetFxRight;
    private Vector3 initialPlayerPos;
    private Vector3 initialBodyPos;
    private Vector3 initialDryerPos;
    private Vector2 defaultColliderSize;

    private void Awake()
    {
        if (skeletonAnimation == null)
        {
            skeletonAnimation = GetComponentInChildren<SkeletonAnimation>();
        }

        if (rb == null)
        {
            rb = GetComponent<Rigidbody2D>();
        }

        if (bodyCollider == null)
        {
            bodyCollider = GetComponent<BoxCollider2D>();
        }

        if (bodyObj == null && !string.IsNullOrEmpty(bodyTag))
        {
            bodyObj = GameObject.FindGameObjectWithTag(bodyTag);
        }

        if (dryerObj == null && !string.IsNullOrEmpty(dryerTag))
        {
            dryerObj = GameObject.FindGameObjectWithTag(dryerTag);
        }
    }

    private void Start()
    {
        InitFsm();
        if (bodyCollider != null)
        {
            defaultColliderSize = bodyCollider.size;
        }
        SetInitialState();
        ShowHintText("A/D 移动", false);
        initialPlayerPos = transform.position;
        if (bodyObj != null)
        {
            initialBodyPos = bodyObj.transform.position;
        }

        if (dryerObj != null)
        {
            initialDryerPos = dryerObj.transform.position;
        }
    }

    private void Update()
    {
        if (fsm == null)
        {
            return;
        }

        fsm.OnUpdate();
        UpdateAdvancedJetFxRelease();
        UpdateUiHints();
        CheckFallReset();
    }

    private void FixedUpdate()
    {
        UpdateGrounded();
    }

    private void InitFsm()
    {
        fsm = new FSM(new BlackBoard());
        headOnlyState = new HeadOnlyState(this);
        headBodyState = new HeadBodyState(this);
        headBodyDryerState = new HeadBodyDryerState(this);
        levelCompleteState = new LevelCompleteState(this);

        fsm.AddState(StateType.HeadOnly, headOnlyState);
        fsm.AddState(StateType.HeadBody, headBodyState);
        fsm.AddState(StateType.HeadBodyDryer, headBodyDryerState);
        fsm.AddState(StateType.LevelComplete, levelCompleteState);
    }

    private void SetInitialState()
    {
        currentState = StateType.HeadOnly;
        fsm.CurrentState = currentState;
        fsm.stateDict[currentState].EnterState();
        PlayLoopAnimation(GetLoopAnimation(currentState));
        ApplyColliderForState(currentState);
    }

    private void SwitchState(StateType nextState, string transitionAnim, bool spawnUpgradeFx = false)
    {
        if (currentState == nextState)
        {
            return;
        }

        StateType previousState = currentState;
        fsm.SwitchState(nextState);
        currentState = nextState;

        if (spawnUpgradeFx)
        {
            SpawnUpgradeFx();
        }

        if (previousState == StateType.HeadOnly && nextState == StateType.HeadBody)
        {
            TriggerJumpHint();
        }
        else if (previousState == StateType.HeadBody && nextState == StateType.HeadBodyDryer)
        {
            TriggerHoldJumpHint();
        }

        PlayStateAnimation(previousState, nextState, transitionAnim);
        ApplyColliderForState(nextState);
    }

    private void ApplyColliderForState(StateType state)
    {
        if (bodyCollider == null)
        {
            return;
        }

        if (defaultColliderSize == Vector2.zero)
        {
            defaultColliderSize = bodyCollider.size;
        }

        if (state == StateType.HeadOnly)
        {
            bodyCollider.size = new Vector2(defaultColliderSize.x, defaultColliderSize.y * 0.5f);
        }
        else
        {
            bodyCollider.size = defaultColliderSize;
        }
    }

    private void UpdateUiHints()
    {
        string desiredText = string.Empty;
        bool desiredPersistent = false;

        if (nearExit && (currentState == StateType.HeadBody || currentState == StateType.HeadBodyDryer))
        {
            desiredText = "Shift 解体";
            desiredPersistent = true;
        }
        else if (currentState == StateType.HeadOnly && nearBody)
        {
            desiredText = "E 组合身体";
            desiredPersistent = true;
        }
        else if (currentState == StateType.HeadBody && nearDryer)
        {
            desiredText = "E 组合吹风机";
            desiredPersistent = true;
        }

        if (string.IsNullOrEmpty(desiredText))
        {
            if (hintPersistent)
            {
                hintPersistent = false;
                hintText = string.Empty;
                SetHintActive(false);
            }

            if (hintTimer > 0f)
            {
                hintTimer -= Time.deltaTime;
                if (hintTimer <= 0f)
                {
                    SetHintActive(false);
                }
            }
        }
        else
        {
            SetHint(desiredText, desiredPersistent);
        }
    }

    private void TriggerJumpHint()
    {
        ShowHintText("Space 喷气", false);
    }

    private void TriggerHoldJumpHint()
    {
        ShowHintText("长按 Space 喷气", false);
    }

    private void ShowHintText(string text, bool persistent)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        SetHint(text, persistent);
    }

    private void SetHint(string text, bool persistent)
    {
        hintText = text;
        hintPersistent = persistent;
        hintTimer = persistent ? 0f : hintDuration;

        if (hintUi == null)
        {
            return;
        }

        hintUi.text = text;
        SetHintActive(true);
    }

    private void SetHintActive(bool show)
    {
        if (hintUi == null)
        {
            return;
        }

        GameObject hintObj = hintUi.gameObject;
        if (hintObj.activeSelf != show)
        {
            hintObj.SetActive(show);
        }
    }

    private void PlayStateAnimation(StateType previousState, StateType nextState, string transitionAnim)
    {
        string loopAnim = GetLoopAnimation(nextState);
        if (!string.IsNullOrEmpty(transitionAnim))
        {
            PlayTransitionAnimation(transitionAnim, loopAnim);
        }
        else
        {
            PlayLoopAnimation(loopAnim);
        }
    }

    private string GetLoopAnimation(StateType state)
    {
        switch (state)
        {
            case StateType.HeadBody:
                return animHeadBody;
            case StateType.HeadBodyDryer:
                return animHeadBodyDryer;
            case StateType.LevelComplete:
                return animHeadOnly;
            default:
                return animHeadOnly;
        }
    }

    private void PlayLoopAnimation(string animName)
    {
        if (skeletonAnimation == null || string.IsNullOrEmpty(animName))
        {
            return;
        }

        skeletonAnimation.AnimationState.SetAnimation(0, animName, true);
    }

    private void PlayTransitionAnimation(string transitionAnim, string loopAnim)
    {
        if (skeletonAnimation == null || string.IsNullOrEmpty(transitionAnim))
        {
            PlayLoopAnimation(loopAnim);
            return;
        }

        skeletonAnimation.AnimationState.SetAnimation(0, transitionAnim, false);
        skeletonAnimation.AnimationState.AddAnimation(0, loopAnim, true, 0f);
    }

    private void HandleMove()
    {
        float input = Input.GetAxisRaw("Horizontal");
        if (input < 0f)
        {
            Vector3 scale = transform.localScale;
            scale.x = -Mathf.Abs(scale.x);
            transform.localScale = scale;
        }
        else if (input > 0f)
        {
            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x);
            transform.localScale = scale;
        }
        if (rb != null)
        {
            rb.velocity = new Vector2(input * moveSpeed, rb.velocity.y);
        }
        else
        {
            transform.position += new Vector3(input * moveSpeed * Time.deltaTime, 0f, 0f);
        }
    }

    private void BaseJet()
    {
        SpawnJetFx();
        if (rb != null)
        {
            rb.velocity = new Vector2(rb.velocity.x, jumpVelocity);
        }
        else
        {
            transform.position += Vector3.up * jumpVelocity * Time.deltaTime;
        }
    }

    private void AdvancedJet()
    {
        if (rb != null)
        {
            rb.velocity = new Vector2(rb.velocity.x, advancedLiftSpeed);
        }
        else
        {
            transform.position += Vector3.up * advancedLiftSpeed * Time.deltaTime;
        }
    }

    private void SpawnJetFx()
    {
        SpawnFx(jetFxPrefab, jetFxAnchor, jetFxOffset);
    }

    private void SpawnUpgradeFx()
    {
        SpawnFx(upgradeFxPrefab, upgradeFxAnchor, upgradeFxOffset);
    }

    private void StartAdvancedJetFx()
    {
        if (activeAdvancedJetFx != null || jetFxPrefab == null)
        {
            return;
        }

        Transform parent = jetFxAnchor != null ? jetFxAnchor : transform;
        activeAdvancedJetFx = Instantiate(jetFxPrefab, parent, false);
        activeAdvancedJetFx.transform.localPosition = jetFxOffset;
        activeAdvancedJetFx.transform.localRotation = jetFxPrefab.transform.rotation;

        activeAdvancedJetFxLeft = Instantiate(jetFxPrefab, parent, false);
        activeAdvancedJetFxLeft.transform.localPosition = jetFxOffset + advancedSideLeftOffset;
        activeAdvancedJetFxLeft.transform.localRotation = jetFxPrefab.transform.rotation;

        activeAdvancedJetFxRight = Instantiate(jetFxPrefab, parent, false);
        activeAdvancedJetFxRight.transform.localPosition = jetFxOffset + advancedSideRightOffset;
        activeAdvancedJetFxRight.transform.localRotation = jetFxPrefab.transform.rotation;
    }

    private void StopAdvancedJetFx()
    {
        if (activeAdvancedJetFx == null)
        {
            return;
        }

        Destroy(activeAdvancedJetFx);
        activeAdvancedJetFx = null;

        if (activeAdvancedJetFxLeft != null)
        {
            Destroy(activeAdvancedJetFxLeft);
            activeAdvancedJetFxLeft = null;
        }

        if (activeAdvancedJetFxRight != null)
        {
            Destroy(activeAdvancedJetFxRight);
            activeAdvancedJetFxRight = null;
        }
    }

    private void SpawnFx(GameObject prefab, Transform anchor, Vector3 offset)
    {
        if (prefab == null)
        {
            return;
        }

        Transform parent = anchor != null ? anchor : transform;
        GameObject fx = Instantiate(prefab, parent, false);
        fx.transform.localPosition = offset;
        fx.transform.localRotation = prefab.transform.rotation;
        if (fxLifetime > 0f)
        {
            Destroy(fx, fxLifetime);
        }
    }

    private void CombineBody()
    {
        if (bodyObj == null)
        {
            return;
        }

        bodyObj.SetActive(false);
        nearBody = false;
        SwitchState(StateType.HeadBody, null, true);
    }

    private void CombineDryer()
    {
        if (dryerObj == null)
        {
            return;
        }

        dryerObj.SetActive(false);
        nearDryer = false;
        SwitchState(StateType.HeadBodyDryer, null, true);
    }

    private void DetachBodyToHeadOnly()
    {
        if (bodyObj != null)
        {
            bodyObj.transform.position = transform.position;
            bodyObj.SetActive(true);
        }

        SwitchState(StateType.HeadOnly, anim2to1, false);
    }

    private void DetachDryerToHeadBody()
    {
        isAdvancedJetting = false;
        if (dryerObj != null)
        {
            dryerObj.transform.position = transform.position;
            dryerObj.SetActive(true);
            Rigidbody2D dryerRb = dryerObj.GetComponent<Rigidbody2D>();
            if (dryerRb != null)
            {
                dryerRb.velocity = Vector2.zero;
            }
        }

        SwitchState(StateType.HeadBody, anim3to2, false);
    }

    private void TryCompleteLevel()
    {
        if (!nearExit)
        {
            return;
        }

        StopAdvancedJetFx();
        isAdvancedJetting = false;
        SwitchState(StateType.LevelComplete, null, false);

        if (!string.IsNullOrEmpty(successSceneName))
        {
            SceneManager.LoadScene(successSceneName);
        }
    }

    private void UpdateGrounded()
    {
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);
        isGrounded = hit.collider != null;
    }

    private void UpdateAdvancedJetFxRelease()
    {
        if (activeAdvancedJetFx == null)
        {
            return;
        }

        if (!Input.GetKey(KeyCode.Space))
        {
            StopAdvancedJetFx();
            isAdvancedJetting = false;
            dryerHoldTime = 0f;
        }
    }

    private void CheckFallReset()
    {
        if (transform.position.y >= -10f)
        {
            return;
        }

        ResetPlayer();
    }

    private void ResetPlayer()
    {
        StopAdvancedJetFx();
        isAdvancedJetting = false;
        dryerHoldTime = 0f;

        transform.position = initialPlayerPos;
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        if (bodyObj != null)
        {
            bodyObj.transform.position = initialBodyPos;
            bodyObj.SetActive(true);
        }

        if (dryerObj != null)
        {
            dryerObj.transform.position = initialDryerPos;
            dryerObj.SetActive(true);
            Rigidbody2D dryerRb = dryerObj.GetComponent<Rigidbody2D>();
            if (dryerRb != null)
            {
                dryerRb.velocity = Vector2.zero;
                dryerRb.angularVelocity = 0f;
            }
        }

        nearBody = false;
        nearDryer = false;
        nearExit = false;

        SwitchState(StateType.HeadOnly, null, false);
        SetHintActive(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!string.IsNullOrEmpty(bodyTag) && other.CompareTag(bodyTag))
        {
            nearBody = true;
            bodyObj = other.gameObject;
        }
        else if (!string.IsNullOrEmpty(dryerTag) && other.CompareTag(dryerTag))
        {
            nearDryer = true;
            dryerObj = other.gameObject;
        }
        else if (!string.IsNullOrEmpty(exitTag) && other.CompareTag(exitTag))
        {
            nearExit = true;
            TryCompleteLevel();
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!string.IsNullOrEmpty(bodyTag) && other.CompareTag(bodyTag))
        {
            nearBody = false;
        }
        else if (!string.IsNullOrEmpty(dryerTag) && other.CompareTag(dryerTag))
        {
            nearDryer = false;
        }
        else if (!string.IsNullOrEmpty(exitTag) && other.CompareTag(exitTag))
        {
            nearExit = false;
        }
    }

    private class HeadOnlyState : IState
    {
        private readonly PlayerController ctx;

        public HeadOnlyState(PlayerController ctx)
        {
            this.ctx = ctx;
        }

        public void EnterState()
        {
            ctx.dryerHoldTime = 0f;
        }

        public void UpdateState()
        {
            ctx.HandleMove();

            if (ctx.nearBody && Input.GetKeyDown(KeyCode.E))
            {
                ctx.CombineBody();
                return;
            }

            ctx.TryCompleteLevel();
        }

        public void ExitState() { }
    }

    private class HeadBodyState : IState
    {
        private readonly PlayerController ctx;

        public HeadBodyState(PlayerController ctx)
        {
            this.ctx = ctx;
        }

        public void EnterState()
        {
            ctx.dryerHoldTime = 0f;
        }

        public void UpdateState()
        {
            ctx.HandleMove();

            if (Input.GetKeyDown(KeyCode.Space) && ctx.isGrounded)
            {
                ctx.BaseJet();
            }

            if (ctx.nearDryer && Input.GetKeyDown(KeyCode.E))
            {
                ctx.CombineDryer();
                return;
            }

            if (Input.GetKeyDown(KeyCode.LeftShift))
            {
                ctx.DetachBodyToHeadOnly();
            }
        }

        public void ExitState() { }
    }

    private class HeadBodyDryerState : IState
    {
        private readonly PlayerController ctx;

        public HeadBodyDryerState(PlayerController ctx)
        {
            this.ctx = ctx;
        }

        public void EnterState()
        {
            ctx.dryerHoldTime = 0f;
        }

        public void UpdateState()
        {
            ctx.HandleMove();

            if (Input.GetKeyDown(KeyCode.Space) && ctx.isGrounded)
            {
                ctx.SpawnJetFx();
                ctx.StartAdvancedJetFx();
                ctx.isAdvancedJetting = true;
            }

            if (Input.GetKey(KeyCode.Space) && ctx.isAdvancedJetting)
            {
                ctx.AdvancedJet();
                ctx.dryerHoldTime += Time.deltaTime;
                if (ctx.dryerHoldTime >= ctx.dryerMaxHoldTime)
                {
                    ctx.DetachDryerToHeadBody();
                    return;
                }
            }
            else if (!Input.GetKey(KeyCode.Space) && ctx.isAdvancedJetting)
            {
                ctx.dryerHoldTime = 0f;
                ctx.isAdvancedJetting = false;
                ctx.StopAdvancedJetFx();
            }

            if (Input.GetKeyDown(KeyCode.LeftShift))
            {
                ctx.DetachDryerToHeadBody();
            }
        }

        public void ExitState() { }
    }

    private class LevelCompleteState : IState
    {
        private readonly PlayerController ctx;

        public LevelCompleteState(PlayerController ctx)
        {
            this.ctx = ctx;
        }

        public void EnterState()
        {
            if (ctx.rb != null)
            {
                ctx.rb.velocity = Vector2.zero;
            }
        }

        public void UpdateState() { }

        public void ExitState() { }
    }
}
