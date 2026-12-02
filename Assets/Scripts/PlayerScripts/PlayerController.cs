using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerController : MonoBehaviour, IDamageable
{
    //=================================== ステータス (Max値) =====================================
    private int _maxHp;
    private int _maxAtk;
    private int _maxDef;
    private int _maxEnergy;
    private int _maxStamina;

    private float _maxPhysResist;      // 物理耐性
    private float _maxElectronicResist;// 電子耐性

    private float _maxCritRate;  // 0.0～1.0で管理 (0.05 = 5%)
    private float _maxCritDamage;// 0.5 = 50%

    //=================================== ステータス (現在値) =====================================
    private int _currentHp;
    private int _currentAtk;
    private int _currentDef;
    private int _currentEnergy;
    private int _currentStamina;

    private float _currentPhysResist;      // 物理耐性
    private float _currentElectronicResist;// 電子耐性

    private float _currentCritRate;  // 0.0～1.0で管理 (0.05 = 5%)
    private float _currentCritDamage;// 0.5 = 50%

    //=================================== バフ増加値 =====================================
    private float [] Buffs = new float[Enum.GetValues(typeof(BuffType)).Length];

    //=================================== スタック上限 =====================================
    private int[] BuffStacks = new int[Enum.GetValues(typeof(BuffType)).Length];

    //=================================== フィールド =====================================
    [SerializeField] private GameController _gameController;
    [SerializeField] private CameraController _cameraController;
    [SerializeField] private PlayerDataSO _playerData;
    [SerializeField] private GameObject _sword;
    [SerializeField] private GameObject[] _guns = new GameObject[2];
    [SerializeField] private GameObject _powerBoostEffect;
    [SerializeField] private PlayerHitBox[] _hitBoxs = new PlayerHitBox[3];
    [SerializeField] private Image _staminaBackground;
    [SerializeField] private CanvasGroup _staminaCanvasGroup;
    [SerializeField] private LookAt _lookAt;

    // SliderTypの容量に合わせる
    private Coroutine[] _coroutines = new Coroutine[System.Enum.GetValues(typeof(SliderType)).Length];
    private Coroutine _rapidFireOn, _updatePlayerStamina, _regenerateStamina, _displayDamageVignette;
    private Camera _mainCamera;// 発砲時のRayの基準点になる
    private Rigidbody _playerRb;
    private Animator _playerAnimator;

    private int _staminaConsumption = 12;
    private int _attackCount = 0;
    private int _shotCost = 2;

    [SerializeField] private float _upperOffset, _rightOffset;
    private float _toughnessStrippingValue;// 削靭値
    private float _horizontal;
    private float _vertical;
    private float _gunfireRange = 500f;
    private float _shootingCooldown = 0.1f;// 銃撃のクールダウン
    private float _comboTimeout = 1.0f;    // コンボ受付の猶予時間
    private float _staminaRegenerationDelay = 1.4f;// スタミナ回復が始まるまでの遅延

    private float _shootingTimer;
    private float _comboTimer;

    
    private float _playerRushSpeed = 3.2f;
    private float _playerRotateSpeed = 10.0f;
    private float _playerSpeed = 1.5f;

    private bool _isRunning = false;
    private bool _powerBoost = false;
    private bool _gunFireMode = false;
    private bool _defeated = false;
    private bool _startAttackTimer = false;
    private bool _avoidance = false;
    private bool _isAttacking = false;

    private Vector3 _playerRushVelocity;
    private Vector3 _moveDirection;

    private void Awake()
    {
        // ステータスを適用
        SetStats();

        _powerBoostEffect.gameObject.SetActive(false);
    }

    private void Start()
    {
        // 透明化処理
        HideObjects();

        _mainCamera = Camera.main;
        _playerRb = GetComponent<Rigidbody>();
        _playerAnimator = GetComponent<Animator>();
    }

    private void Update()
    {
        // ダウンしたら操作不可
        if (_defeated) return;

        // 挙動制御
        MovePlayer();

        // 通常攻撃
        PlayerAttack();

        // 通常攻撃コンボ・タイマー
        AttackTimer();

        // 銃撃モード切り替え処理
        SwitchToGunFireMode();

        // 銃撃
        RapidFire();
    }

    private void LateUpdate()
    {
        // スタミナゲージの追従処理
        UpdateStaminaGaugePosition();
    }

    //=================================== 初期処理 =====================================
    // ステータスをセット
    private void SetStats()
    {
        int _stageLevel = PlayerPrefs.GetInt("StageLevel", 10);
        float _stageLevelMultiplier = PlayerPrefs.GetFloat("StageLevelMultiplier", 0.2f);

        int _hp = PlayerPrefs.GetInt("PlayerHp", _playerData.BaseHp);
        int _atk = PlayerPrefs.GetInt("PlayerAtk", _playerData.BaseAtk);
        int _def = PlayerPrefs.GetInt("PlayerDef", _playerData.BaseDef);
        int _energy = PlayerPrefs.GetInt("PlayerEnergy", _playerData.BaseEnergy);
        int _stamina = PlayerPrefs.GetInt("PlayerStamina", _playerData.BaseStamina);

        float _physResist = PlayerPrefs.GetFloat("PlayerPhysResist", _playerData.BasePhysResist);
        float _electronicResist = PlayerPrefs.GetFloat("PlayerElectronicResist", _playerData.BaseElectronicResist);
        float _critRate = PlayerPrefs.GetFloat("PlayerCritRate", _playerData.BaseCritRate);
        float _critDamage = PlayerPrefs.GetFloat("PlayerCritDamage", _playerData.BaseCritDamage);

        // Max
        _maxHp = _hp;
        _maxAtk = _atk;
        _maxDef = _def;
        _maxEnergy = _energy;
        _maxStamina = _stamina;
        _maxPhysResist = _physResist;
        _maxElectronicResist = _electronicResist;
        _maxCritRate = _critRate;
        _maxCritDamage = _critDamage;
        
        // 現在値
        _currentHp = _maxHp;
        _currentAtk = _maxAtk;
        _currentDef = _maxDef;
        _currentStamina = _maxStamina;
        _currentPhysResist = _maxPhysResist;
        _currentElectronicResist = _maxElectronicResist;
        _currentCritRate = _maxCritRate;
        _currentCritDamage = _maxCritDamage;

        // 削靭値
        _toughnessStrippingValue = _atk * 0.82f;

        foreach (var hitBox in _hitBoxs)
        {
            hitBox.SetToughnessStrippingValue(_toughnessStrippingValue);
        }

        // HPをUIに反映する
        int beforeValue = _currentHp;
        _coroutines[(int)SliderType.PlayerHpSlider] = StartCoroutine(_gameController.UpdateSlider(SliderType.PlayerHpSlider, _currentHp, beforeValue, _maxHp));

        // エネルギー量をUIに反映する
        beforeValue = _currentEnergy;
        _coroutines[(int)SliderType.PlayerEnergySlider] = StartCoroutine(_gameController.UpdateSlider(SliderType.PlayerEnergySlider, _currentEnergy, beforeValue, _maxEnergy));
    }

    private void HideObjects()
    {
        // 非アクティブ化処理
        foreach (var gun in _guns) if (gun != null) gun.gameObject.SetActive(false);
        _staminaCanvasGroup.alpha = 0f;
        AttackColliderAllOff();
    }

    //=================================== イベント関数 =====================================
    /// <summary>
    /// 通常攻撃一段目
    /// （コライダーをON）
    /// </summary>
    public void Attack1()
    {
        if (_avoidance || _gunFireMode || _defeated) return;

        _hitBoxs[0].HitBoxOn();
    }

    /// <summary>
    /// 通常攻撃二段目
    /// （コライダーをON）
    /// </summary>
    public void Attack2()
    {
        if (_avoidance || _gunFireMode || _defeated) return;

        _hitBoxs[1].HitBoxOn();
    }

    /// <summary>
    /// 通常攻撃三段目
    /// （コライダーをON）
    /// </summary>
    public void Attack3()
    {
        if (_avoidance || _gunFireMode || _defeated) return;

        _hitBoxs[2].HitBoxOn();
    }

    /// <summary>
    /// 攻撃用コライダーをすべて OFF
    /// </summary>
    public void AttackColliderAllOff()
    {
        foreach (var hitBoxes in _hitBoxs)
        {
            hitBoxes.HitBoxOff();
        }
    }

    /// <summary>
    /// コンボのカウントを開始
    /// 同時に攻撃終了のフラグ
    /// </summary>
    public void StartAttackTimer()
    {   
        _isAttacking = false;
        _startAttackTimer = true;
    }

    /// <summary>
    /// 発砲処理
    /// </summary>
    public void Fire()
    {
        Ray ray = _mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;

        // デバッグ用にシーン画面に赤い線を表示
        Debug.DrawRay(ray.origin, ray.direction * _gunfireRange, Color.red, 0.5f);

        // レイを飛ばして何かに当たったら
        if (Physics.Raycast(ray, out hit, _gunfireRange))
        {
            if (hit.collider.transform.root.CompareTag("Enemy"))
            {
                IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();

                if (damageable != null)
                {
                    float multiplier = _playerData.FirstShotMultiplier;

                    (bool isCritical, int damage) = CalculateDamage(multiplier);

                    damageable.TakeDamage(DamageType.ElectronicDamage, damage, _toughnessStrippingValue, isCritical);
                }
            }
        }

        int beforeValue = _currentEnergy;
        _currentEnergy -= _shotCost;

        _currentEnergy = Mathf.Max(_currentEnergy, 0);

        // プレイヤーのエネルギー量をUIに反映する（GameController に通知を送る）
        if (_coroutines[(int)SliderType.PlayerEnergySlider] != null) StopCoroutine(_coroutines[(int)SliderType.PlayerEnergySlider]);
        _coroutines[(int)SliderType.PlayerEnergySlider] = StartCoroutine(_gameController.UpdateSlider(SliderType.PlayerEnergySlider, _currentEnergy, beforeValue, _maxEnergy));
    }
    
    /// <summary>
    /// 回避終了
    /// </summary>
    public void AvoidanceOff()
    {
        _avoidance = false;
        
        // 回避後は通常攻撃を発動可能
        _isAttacking = false;
        
    }

    //=================================== プレイヤーの移動制御 =====================================
    // 移動制御
    private void MovePlayer()
    {
        if (Input.GetKeyDown(KeyCode.W) ||
            Input.GetKeyDown(KeyCode.S) ||
            Input.GetKeyDown(KeyCode.A) ||
            Input.GetKeyDown(KeyCode.D) ||
            Input.GetKeyDown(KeyCode.UpArrow) ||
            Input.GetKeyDown(KeyCode.DownArrow) ||
            Input.GetKeyDown(KeyCode.LeftArrow) ||
            Input.GetKeyDown(KeyCode.RightArrow) ||
            Input.GetKeyDown(KeyCode.LeftShift) ||
            Input.GetKeyDown(KeyCode.RightShift) ||
            Input.GetMouseButtonDown(1))
        {
            _isRunning = true;
        }

        if (Input.GetKey(KeyCode.W) ||
            Input.GetKey(KeyCode.S) ||
            Input.GetKey(KeyCode.A) ||
            Input.GetKey(KeyCode.D) ||
            Input.GetKey(KeyCode.UpArrow) ||
            Input.GetKey(KeyCode.DownArrow) ||
            Input.GetKey(KeyCode.LeftArrow) ||
            Input.GetKey(KeyCode.RightArrow))
        {
            if (!_avoidance) _playerRushVelocity = Vector3.zero;
        }

        if (!_gunFireMode && !_defeated && _isRunning)
        {
            if (!_isAttacking && !_avoidance)
            {
                float t = Time.deltaTime;

                _horizontal = Input.GetAxisRaw("Horizontal");
                _vertical = Input.GetAxisRaw("Vertical");
                _moveDirection = new Vector3(_horizontal, 0f, _vertical).normalized;

                // 回転
                if (_moveDirection != Vector3.zero)
                {
                    // 向きたい方向への回転を作る（LookRotatio）
                    Quaternion targetRotation = Quaternion.LookRotation(_moveDirection);
                    // 滑らかに回転させる（Slerp）
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, t * _playerRotateSpeed);
                }

                int animValue = (Mathf.Abs((int)_horizontal) > 0 || Mathf.Abs((int)_vertical) > 0) ? 1 : 0;
                _playerAnimator.SetInteger("Run", animValue);
            }

            Vector3 moveVelocity = Vector3.zero;
            Vector3 rushVelocity = Vector3.zero;

            // 回避処理
            rushVelocity = Avoidance(_moveDirection);

            // 移動速度を算出
            float moveSpeed = _playerSpeed * (1f + Buffs[(int)BuffType.SpeedUp]);
            // 回避時は移動速度を差し引く
            if (_moveDirection != Vector3.zero) rushVelocity = _playerRushVelocity / 3;

            moveVelocity = _moveDirection * moveSpeed;

            if (!_isAttacking)
            {
                // 回避速度と通常移動速度を合算
                _playerRb.linearVelocity = new Vector3(
                    moveVelocity.x + rushVelocity.x,
                    _playerRb.linearVelocity.y,
                    moveVelocity.z + rushVelocity.z
                    );
            }

            // 回避速度を徐々に落とす
            _playerRushVelocity = Vector3.MoveTowards(
                _playerRushVelocity,
                Vector3.zero,
                5f * Time.deltaTime
                );
        }
    }

    // 移動を強制的に止める
    private void StopMovement()
    {
        _playerRb.linearVelocity = new Vector3(0, _playerRb.linearVelocity.y, 0);
        _playerRushVelocity = Vector3.zero;
        _playerAnimator.SetInteger("Run", 0);
    }

    // 回避処理
    // NOTE:回避後は時間外でなければ、次の攻撃につなげられる
    private Vector3 Avoidance(Vector3 direction)
    {
        // 回避
        if (Input.GetKeyDown(KeyCode.LeftShift) ||
            Input.GetKeyDown(KeyCode.RightShift) ||
            Input.GetMouseButtonDown(1))
        {
            if (_currentStamina > 0 && _avoidance == false)
            {
                float rushSpeed = 0;

                _avoidance = true;
                _staminaCanvasGroup.alpha = 1f;

                // 銃撃処理を中断
                if (_gunFireMode)
                {
                    if (_rapidFireOn != null)
                    {
                        StopCoroutine(_rapidFireOn);
                        _rapidFireOn = null;
                    }

                    RapidFireOff();
                }

                if (_isAttacking)
                {
                    AttackColliderAllOff();
                    StartAttackTimer();
                }

                _playerAnimator.ResetTrigger("FirstStrike");
                _playerAnimator.ResetTrigger("SecondStrike");
                _playerAnimator.ResetTrigger("ThirdStrike");
                _playerAnimator.ResetTrigger("Run");

                // 回避アニメション
                _playerAnimator.SetTrigger("Dodge");

                // スタミナ消費
                int beforeValue = _currentStamina;
                _currentStamina -= _staminaConsumption;
                if (_currentStamina < 0) _currentStamina = 0;

                if (direction != Vector3.zero)
                {
                    // 移動方向に対して瞬時に回転
                    transform.rotation = Quaternion.LookRotation(direction);
                    rushSpeed = _playerRushSpeed;
                }
                else
                {
                    direction = transform.forward * -1;
                    rushSpeed = _playerRushSpeed / 1.5f;
                }

                // 自身の前方方向へ突進
                _playerRushVelocity = direction.normalized * rushSpeed;

                //プレイヤーのスタミナ量をUIに反映する
                if (_updatePlayerStamina != null) StopCoroutine(_updatePlayerStamina);
                _updatePlayerStamina = StartCoroutine(_gameController.UpdatePlayerStamina(_currentStamina, beforeValue, _maxStamina));

                // スタミナ自動回復
                if (_regenerateStamina != null) StopCoroutine(_regenerateStamina);
                _regenerateStamina = StartCoroutine(RegenerateStamina());
            }
        }

        return _playerRushVelocity;
    }

    // スタミナ自動回復
    private IEnumerator RegenerateStamina()
    {
        yield return new WaitForSeconds(_staminaRegenerationDelay);

        while (_currentStamina < _maxStamina)
        {
            int beforeValue = _currentStamina;
            _currentStamina++;

            if (_currentStamina > _maxStamina) _currentStamina = _maxStamina;

            // プレイヤーのスタミナ量をUIに反映する
            if (_updatePlayerStamina != null) StopCoroutine(_updatePlayerStamina);
            _updatePlayerStamina = StartCoroutine(_gameController.UpdatePlayerStamina(_currentStamina, beforeValue, _maxStamina));

            yield return new WaitForSeconds(0.05f);
        }

        float timer = 0;

        while (timer < 1.4)
        {
            timer += Time.deltaTime;
            yield return null;
        }

        while (_staminaCanvasGroup.alpha > 0)
        {
            _staminaCanvasGroup.alpha -= Time.deltaTime;
            yield return null;
        }

        _staminaCanvasGroup.alpha = 0f;
    }

    //=================================== プレイヤーの攻撃制御 =====================================
    // 通常攻撃処理
    private void PlayerAttack()
    {
        // 銃撃モードの時、通常攻撃を無視
        if (_gunFireMode) return;
        // 回避中は、通常攻撃を無視
        if (_avoidance) return;
        // マウスが接続されてるか確認
        if (Mouse.current == null) return;

        // 通常攻撃
        if (Input.GetMouseButton(0) && _isAttacking == false)
        {
            _isRunning = false;

            // 移動を強制的に止める
            StopMovement();
            AttackColliderAllOff();

            // 敵の方角に対して振り向く
            if (_lookAt.TryGetNearestEnemy(out Vector3 direction))
            {
                transform.rotation = Quaternion.LookRotation(direction);
            }

            _isAttacking = true;      // 攻撃中フラグを立てる
            _startAttackTimer = false;// タイマーを止める
            _comboTimer = 0f;         // タイマーをリセット

            if (_attackCount == 0)
            {
                _attackCount++;
                _playerAnimator.SetTrigger("FirstStrike");
            }
            else if (_attackCount == 1)
            {
                _attackCount++;
                _playerAnimator.SetTrigger("SecondStrike");
            }
            else if (_attackCount == 2)
            {
                _attackCount = 0;// 3段目が終わったらコンボ頭に戻す
                _playerAnimator.SetTrigger("ThirdStrike");
            }
        }
    }

    // 攻撃のコンボ・タイマーを開始
    private void AttackTimer()
    {
        if (_startAttackTimer)
        {
            _comboTimer += Time.deltaTime;

            if (_comboTimer >= _comboTimeout)
            {
                _isRunning = true;
                _startAttackTimer = false; // カウント停止
                _attackCount = 0;
                _comboTimer = 0f;
            }
        }
    }

    // 銃撃モード切り替え処理
    private void SwitchToGunFireMode()
    {
        // 銃撃可能か確認
        if (_currentEnergy < _maxEnergy) return;
        //if (_avoidance || _isAttacking) return;

        if (Input.GetKeyDown(KeyCode.Q))
        {
            // 一瞬移動を強制的に止める
            //StopMovement();

            // 銃撃モード ON
            //RapidFireOn();

            // 強化状態
            if (_powerBoost) return;
            StartCoroutine(Reinforcement());
        }
    }

    // 銃撃処理
    private void RapidFire()
    {
        if (!_gunFireMode || _defeated || _avoidance) return;

        // カメラをマウスで動かす処理
        _cameraController.MoveCamera();

        // クールダウンの更新とチェック
        _shootingTimer += Time.deltaTime;
        if (_shootingTimer < _shootingCooldown) return;

        // エネルギ残高が足りない場合
        if (_currentEnergy <= 0)
        {
            RapidFireOff();
            return;
        }

        // 銃撃
        if (Input.GetMouseButton(0))
        {
            _shootingTimer = 0;
            _playerAnimator.SetTrigger("Fire");
        }
    }

    //=================================== スタミナゲージの追従処理 =====================================
    // 追従処理
    private void UpdateStaminaGaugePosition()
    {
        Vector3 targetPosition = this.transform.position + Vector3.up * _upperOffset + _mainCamera.transform.transform.right * _rightOffset;
        Vector3 screenPosition = _mainCamera.WorldToScreenPoint(targetPosition);
        _staminaBackground.rectTransform.position = screenPosition;
    }

    //=================================== プレイヤーの状態切り替え処理 =====================================
    // 開始演出
    private void RapidFireOn()
    {
        // 武器を切り替える
        _sword.gameObject.SetActive(false);
        foreach (var gun in _guns) gun.gameObject.SetActive(true);

        // 一人称視点に切り替える
        _cameraController.ChangeToSubCamera();

        // 銃撃開始モーション
        _playerAnimator.SetTrigger("FireOn");

        _shootingTimer = _shootingCooldown;

        // 銃撃開始
        _gunFireMode = true;
        _rapidFireOn = null;
    }

    // 銃撃終了
    private void  RapidFireOff()
    {
        // 武器を切り替える
        _sword.gameObject.SetActive(true);
        foreach (var gun in _guns) gun.gameObject.SetActive(false);

        _gunFireMode = false;// 銃撃停止

        // 銃撃終了モーション
        _playerAnimator.SetTrigger("FireOff");

        // 三人称視点に戻す
        _cameraController.ChangeToMainCamera();
    }

    // 強化状態
    private IEnumerator Reinforcement()
    {
        _powerBoost = true;
        _powerBoostEffect.gameObject.SetActive(true);
        float amount = 0.2f;

        // 属性をエネルギーに変換
        foreach (var hitBox in _hitBoxs)
        {
            hitBox.DamageType = DamageType.ElectronicDamage;
        }

        // パラメーター上昇
        Buffs[(int)BuffType.AttackUp] += amount;
        Buffs[(int)BuffType.DefUp] += amount;
        Buffs[(int)BuffType.CritDamageUp] += amount;

        while (_currentEnergy > 0)
        {
            int beforeValue = _currentEnergy;
            _currentEnergy--;
            _currentEnergy = Mathf.Max(_currentEnergy, 0);

            // エネルギー回復量を UI に反映（GameController に通知を出す）
            if (_coroutines[(int)SliderType.PlayerEnergySlider] != null) StopCoroutine(_coroutines[(int)SliderType.PlayerEnergySlider]);
            _coroutines[(int)SliderType.PlayerEnergySlider] = StartCoroutine(_gameController.UpdateSlider(SliderType.PlayerEnergySlider, _currentEnergy, beforeValue, _maxEnergy));

            yield return new WaitForSeconds(0.1f);
        }

        // 属性を物理に変換
        foreach (var hitBox in _hitBoxs)
        {
            hitBox.DamageType = DamageType.PhysDamage;
        }

        // パラメーターを元に戻す
        Buffs[(int)BuffType.AttackUp] -= amount;
        Buffs[(int)BuffType.DefUp] -= amount;
        Buffs[(int)BuffType.CritDamageUp] -= amount;

        _powerBoostEffect.gameObject.SetActive(false);
        _powerBoost = false;
    }

    //=================================== ダメージ計算処理・取得処理 =====================================
    // ダメージ計算算式：基礎攻撃力 x (1 + 攻撃力バフ) x ダメージ倍率 x(1 + 会心ダメージ)
    public (bool, int) CalculateDamage(float damageMultiplier)
    {
        bool isCritical = UnityEngine.Random.value <= _currentCritRate;
        float finalDamage = _currentAtk * (1 + Buffs[(int)BuffType.AttackUp]) * damageMultiplier * (isCritical ? (1 + _currentCritDamage) * (1 + Buffs[(int)BuffType.CritDamageUp]) : 1.0f);
        return (isCritical, (int)finalDamage);
    }

    // ダメージを受け取る：(受けたダメージ - 防御力 x (1 + 防御力バフ)) x (1 - 耐性%)
    public void TakeDamage(DamageType damageType, int damage, float toughnessStrippingValue, bool isCritical)
    {
        if (!isActiveAndEnabled) return;
        if (_defeated) return;
        if (_currentHp <= 0) return;

        if (_avoidance)
        {
            Debug.Log("回避成功！");
        }
        else
        {
            // ビネット処理
            if (_displayDamageVignette != null) StopCoroutine(_displayDamageVignette);
            _displayDamageVignette = StartCoroutine(_gameController.DisplayDamageVignette());

            // ダメージタイプに応じた耐性を取得する
            float targetResist = 0f;

            if (damageType == DamageType.PhysDamage)
            {
                targetResist = _currentPhysResist;
            }
            else if (damageType == DamageType.ElectronicDamage)
            {
                targetResist = _currentElectronicResist;
            }

            float baseDamage = Mathf.Max(damage - _currentDef * (1 + Buffs[(int)BuffType.DefUp]), 1f);
            int finalDamage = Mathf.RoundToInt(baseDamage * (1f - targetResist));
            finalDamage = Mathf.Max(finalDamage, 1);

            int beforeValue = _currentHp;

            // HPの変動と死亡処理
            _currentHp -= finalDamage;
            _currentHp = Mathf.Max(_currentHp, 0);
            Debug.Log("ダメージを受けた：" + finalDamage + "　残りHP：" + _currentHp);

            // プレイヤーの HP量を UIに反映する（GameController に通知を送る）
            if (_coroutines[(int)SliderType.PlayerHpSlider] != null) StopCoroutine(_coroutines[(int)SliderType.PlayerHpSlider]);
            _coroutines[(int)SliderType.PlayerHpSlider] = StartCoroutine(_gameController.UpdateSlider(SliderType.PlayerHpSlider, _currentHp, beforeValue, _maxHp));

            if (_currentHp == 0)
            {
                Defeated();
            }
        }
    }

    //=================================== リタイア処理 =====================================
    // リタイア演出実行関数
    private void Defeated()
    {
        _defeated = true;
        _playerAnimator.SetTrigger("Death");
        StopMovement();
        AttackColliderAllOff();
        _gameController.GameSet(BattleResult.Lose);// GameControllerに通知を出す
    }

    //=================================== バフ処理・回復処理 =====================================
    /// <summary>
    /// 回復を受け取る関数
    /// </summary>
    public void ApplyHeal(HealType type, int amount)
    {
        if (_currentHp <= 0) return;
        int beforeValue;

        switch (type)
        {
            // HP 回復
            case HealType.HealHp:
                beforeValue = _currentHp;
                _currentHp += amount;
                if (_currentHp > _maxHp) _currentHp = _maxHp;
                // プレイヤーの HP量を UIに反映する（GameController に通知を送る）
                if (_coroutines[(int)SliderType.PlayerHpSlider] != null) StopCoroutine(_coroutines[(int)SliderType.PlayerHpSlider]);
                _coroutines[(int)SliderType.PlayerHpSlider] = StartCoroutine(_gameController.UpdateSlider(SliderType.PlayerHpSlider, _currentHp, beforeValue, _maxHp));
                break;

            // エネルギ補充
            case HealType.HealEnergy:
                beforeValue = _currentEnergy;
                _currentEnergy += amount;
                if (_currentEnergy > _maxEnergy) _currentEnergy = _maxEnergy;
                // プレイヤーのエネルギー量をUIに反映する（GameController に通知を送る）
                if (_coroutines[(int)SliderType.PlayerEnergySlider] != null) StopCoroutine(_coroutines[(int)SliderType.PlayerEnergySlider]);
                _coroutines[(int)SliderType.PlayerEnergySlider] = StartCoroutine(_gameController.UpdateSlider(SliderType.PlayerEnergySlider, _currentEnergy, beforeValue, _maxEnergy));
                break;
        }
    }

    /// <summary>
    /// バフを受け取る関数
    /// </summary>
    public void ApplyBuff(BuffType type, float amount, float duration, int limit)
    {
        if (_currentHp <= 0) return;

        int index = (int)type;

        if (index < 0 || index >= Buffs.Length) return;
        if (BuffStacks[index] >= limit) return;
        if (amount <= 0 || duration <= 0) return;
        int stack = ++BuffStacks[index];

        Buffs[index] += amount;
        Debug.Log($"{type}：{amount * stack}増加 持続時間：{duration}");

        // 対応するアイコンを表示
        _gameController.DisplayBuffIcon(type, stack);

        // カウントダウン開始
        StartCoroutine(BuffCountdown(type, amount, duration));
    }

    // バフ持続時間の管理（独立してカウントする）
    private IEnumerator BuffCountdown(BuffType type, float amount, float duration)
    {
        while (duration > 0)
        {
            duration -= Time.deltaTime;
            yield return null;
        }

        int stack = --BuffStacks[(int)type];
        Buffs[(int)type] -= amount;

        // アイコンに反映する
        _gameController.BuffExpired(type, stack);
    }
    
    /// <summary>
    /// エネルギー回復
    /// </summary>
    public void ChargeEnergy(HitBoxType type)
    {
        if (_powerBoost) return;

        int beforeValue = _currentEnergy;

        // エネルギー回復
        if (_currentEnergy < _maxEnergy) _currentEnergy += 5 * (1 + (int)type);
        // 超過分を割く
        if (_currentEnergy > _maxEnergy) _currentEnergy = _maxEnergy;

        // エネルギー回復量を UI に反映（GameController に通知を出す）
        if (_coroutines[(int)SliderType.PlayerEnergySlider] != null) StopCoroutine(_coroutines[(int)SliderType.PlayerEnergySlider]);
        _coroutines[(int)SliderType.PlayerEnergySlider] = StartCoroutine(_gameController.UpdateSlider(SliderType.PlayerEnergySlider, _currentEnergy, beforeValue, _maxEnergy));
    }
}
