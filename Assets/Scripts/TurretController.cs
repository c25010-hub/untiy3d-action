using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum CallType
{
    Performance = 0,
    Normal = 1
}

public enum TurretType
{
    LeftTurret = 0,
    RightTurret = 1
}

public class TurretController : MonoBehaviour, IDamageable
{
    // NOTE:タレットのパラメーターはボスのステータスを参照する
    //=================================== ステータス (Max値) =====================================
    private int _maxHp;
    private int _maxAtk;
    private int _maxDef;

    private float _maxPhysResist;      // 物理耐性
    private float _maxElectronicResist;// 電子耐性

    private float _maxCritRate;  // 0.0～1.0で管理 (0.05 = 5%)
    private float _maxCritDamage;// 0.5 = 50%

    // NOTE:クラス内で格納
    private int _maxEnergy = 100;
    private float _maxFireCooldown = 5f;
    private float _maxToughnessValue;// 靭性値

    //=================================== ステータス (現在値) =====================================
    private int _currentHp;
    private int _currentAtk;
    private int _currentDef;

    private float _currentPhysResist;      // 物理耐性
    private float _currentElectronicResist;// 電子耐性

    private float _currentCritRate;  // 0.0～1.0で管理 (0.05 = 5%)
    private float _currentCritDamage;// 0.5 = 50%

    // NOTE:クラス内で格納
    private int _currentEnergy;
    private float _currentFireCooldown;
    private float _currentToughnessValue;// 靭性値

    //=================================== フィールド =====================================
    [SerializeField] private TurretType _turretType;
    [SerializeField] private SliderType _hpSliderType;
    [SerializeField] private ToughnessSliderType _toughnessSliderType;
    [SerializeField] private SliderType _energySliderType;
    [SerializeField] private DamageTextType _damageTextType;

    [SerializeField] private GameController _gameController;
    [SerializeField] private BossController _bossController;
    [SerializeField] private BossDataSO _bossData;
    [SerializeField] private GameObject _turretStand; // タレットの土台
    [SerializeField] private GameObject _turretShield;// タレットのシールド
    [SerializeField] private GameObject _turretHead;  // タレットの頭部
    [SerializeField] private GameObject _turretMount; // 頭部の取付部位
    [SerializeField] private GameObject[] _muzzles = new GameObject[4];
    [SerializeField] private Image _turretSlider;
    [SerializeField]private TextMeshProUGUI _damageText;// ダメージテキスト
    [SerializeField] private Material[] _turretSliderMaterial = new Material[2];
    [SerializeField] private Collider _turretCollider;

    [SerializeField] private LineRenderer[] _laserGlowLines = new LineRenderer[4];
    [SerializeField] private LineRenderer[] _laserCoreLines = new LineRenderer[4];
    [SerializeField] private LineRenderer[] _laserWarnings = new LineRenderer[4];

    // SliderTypの容量に合わせる
    private Coroutine[] _coroutines = new Coroutine[System.Enum.GetValues(typeof(SliderType)).Length];
    private Coroutine _reGenerateEnergy, _generateTurretAsync, _updateToughnessSlider, _attackRayAsync, _displayDamageText;
    private Camera _mainCamera;
    private Transform _playerTransform;
    private CanvasGroup _damageCanvasGroup;
    private TextMeshProUGUI _damageAttributeText;

    [SerializeField] private float _sliderUpperOffset, _sliderRightOffset, _textUpperOffset, _textRightOffset;
    private float _textStartUpperOffset;
    private float _rotationSpeed  = 10;    // 回転速度
    private float _laserShotMultiplier = 1;// ダメージ倍率
    private float _laserSpeed = 17f;       // レーザーの速度
    private float _damageReductionValue = 0.35f;// 靭性によるダメージ軽減量
    private float[] _traveledDistances = new float[4];
    private float _gunfireRange = 10f;
    private float _energyRegenerationDelay = 5f;
    private float _turretReGenerationDelay = 10f;

    private int _stageLevel;
    private int _shotCost = 20;
    private int _energyReGenerateAmount = 5;

    private bool _toughnessIsCharging = false;
    private bool _isDestroyed = false;
    private bool _readyToFire = false;
    private bool _startCooldown = true;
    private bool[] _isActive = new bool[4];
    
    private Vector3[] _shootingPoints = new Vector3[4];  // レイの初期位置
    private Vector3[] _directions = new Vector3[4];      // レイの方角
    private Vector3[] _currentPositions = new Vector3[4];// レイの次の開始地点
    private Vector3[] _muzzleDirection = new Vector3[4];

    private string[] _damageAttributeNames =
    {
        "物理",
        "電子"
    };

    private void Awake()
    {
        _stageLevel = PlayerPrefs.GetInt("StageLevel", 10);
        _mainCamera = Camera.main;

        _textStartUpperOffset = _textUpperOffset;
        _damageCanvasGroup = _damageText.GetComponent<CanvasGroup>();
        _damageAttributeText = _damageText.transform.GetChild(0).GetComponent<TextMeshProUGUI>();

        // ステージの状態を選択した難易度に合わせる
        ApplyDifficultySettings();

        _turretShield.gameObject.SetActive(false);
        _damageText.gameObject.SetActive(false);
        this.gameObject.SetActive(false);
    }

    void Update()
    {
        if (_bossController.Bossdefeated)
        {
            StopTurret();
            return;
        }

        if (_isDestroyed) return;

        // プレイヤーを追従させる
        LookAtPlayer();
    }

    private void LateUpdate()
    {
        // スライダーの追従処理
        UpdateSliderPosition();
    }


    private void OnDisable()
    {
        // オブジェクト無効家時、靭性ゲージの回復処理を止める
        if (_updateToughnessSlider != null)
        {
            StopCoroutine(_updateToughnessSlider);
            _updateToughnessSlider = null;
        }

        _toughnessIsCharging = false;
    }

    //=================================== 初期処理 =====================================
    // ボスのステータスを適用
    private void SetStatus()
    {
        int _stageLevel = PlayerPrefs.GetInt("StageLevel", 10);
        float _stageLevelMultiplier = PlayerPrefs.GetFloat("StageLevelMultiplier", 0.2f);

        int _baseHp = _bossData.BaseHp / 8;
        int _baseAtk = _bossData.BaseAtk / 4;
        int _baseDef = _bossData.BaseDef / 8;

        float _basePhysResist = _bossData.BasePhysResist / 2;            // 物理耐性
        float _baseElectronicResist = _bossData.BaseElectronicResist / 2;// 電子耐性
        float _baseCritRate = 0f;
        float _baseCritDamage = 0f;

        // 累乗倍率
        float _bossStatusExponent = _bossData.StatusExponent; // ステータスを累乗する値

        // Max値： 基礎ステータス = Bossステータス / 2 x (ステージレベル x 0.2) 0.6乗
        _maxHp = Mathf.RoundToInt(_baseHp * Mathf.Pow(_stageLevel * _stageLevelMultiplier, _bossStatusExponent));
        _maxAtk = Mathf.RoundToInt(_baseAtk * Mathf.Pow(_stageLevel * _stageLevelMultiplier, _bossStatusExponent));
        _maxDef = Mathf.RoundToInt(_baseDef * Mathf.Pow(_stageLevel * _stageLevelMultiplier, _bossStatusExponent));
        _maxPhysResist = _basePhysResist;
        _maxElectronicResist = _baseElectronicResist;
        _maxCritRate = _baseCritRate;
        // 会心ダメージ = 基礎倍率 + (ステージレベル x 0.2) 0.6乗
        _maxCritDamage = _baseCritDamage * Mathf.Pow(_stageLevel * _stageLevelMultiplier, _bossStatusExponent);

        // 現在値
        _currentHp = _maxHp;
        _currentAtk = _maxAtk;
        _currentDef = _maxDef;
        _currentPhysResist = _maxPhysResist;
        _currentElectronicResist = _maxElectronicResist;
        _currentCritRate = _maxCritRate;
        _currentCritDamage = _maxCritDamage;

        //靭性値
        _maxToughnessValue = _maxHp * 0.8f;
        _currentToughnessValue = _maxToughnessValue;

        // 警告レーザーのの位置を初期化
        InitializeWarningLasersPosition();
    }

    // ステージの状態を選択した難易度に合わせる
    private void ApplyDifficultySettings()
    {
        Material newMaterial = null;

        switch (_stageLevel)
        {
            case 10:
                newMaterial = _turretSliderMaterial[0];
                _turretSlider.gameObject.SetActive(false);
                break;

            default:
                SetStatus();
                newMaterial = _turretSliderMaterial[1];
                break;
        }

        // マテリアルを適用
        if (_turretStand.TryGetComponent<Renderer>(out var renderer)) renderer.material = newMaterial;

        // 靭性値をUIに反映する
        _updateToughnessSlider = StartCoroutine(_gameController.UpdateToughnessSlider(_toughnessSliderType, _currentToughnessValue, _currentToughnessValue, _maxToughnessValue));
    }

    //=================================== 動作制御 =====================================
    // プレイヤーを追従させる
    private void LookAtPlayer()
    {
        if (!_readyToFire) return;

        // プレイヤー座標を取得
        _playerTransform = _bossController.PlayerTransform;

        if (_playerTransform != null)
        {
            Vector3 upperDirection = _playerTransform.position - _turretHead.transform.position;
            Vector3 lowerDirection = _playerTransform.position - _turretMount.transform.position;

            for (int i = 0; i < _muzzles.Length; i++)
            {
                _muzzleDirection[i] = _playerTransform.position - _muzzles[i].transform.position;
            }

            // 上下の回転処理
            if (upperDirection != Vector3.zero)
            {
                // ローカル座標に変換
                Vector3 localDirection = _turretMount.transform.InverseTransformDirection(upperDirection);
                // 水平方向の距離（平方根）をラジアン型で求めた後、度数法に戻し、マイナスを掛けて格納
                float targetAngleX = -Mathf.Atan2(localDirection.y, new Vector2(localDirection.x, localDirection.z).magnitude) * Mathf.Rad2Deg;
                // 計算した上下の回転を格納
                Quaternion targetLocalRot = Quaternion.Euler(targetAngleX, 0, 0);
                // Slerpを用いて滑らかに回転させる
                _turretHead.transform.localRotation = Quaternion.Slerp(_turretHead.transform.localRotation, targetLocalRot, _rotationSpeed * Time.deltaTime);
            }

            // 左右の回転処理
            lowerDirection.y = 0;

            if (lowerDirection != Vector3.zero)
            {
                Quaternion lowerTargetRot = Quaternion.LookRotation(lowerDirection);
                _turretMount.transform.rotation = Quaternion.Slerp(_turretMount.transform.rotation, lowerTargetRot, _rotationSpeed * Time.deltaTime);
            }

            // タレットの銃口を動かす
            if (_muzzleDirection.Any(x => x != Vector3.zero))
            {
                for(int i = 0; i < _muzzles.Length; i++)
                {
                    Quaternion targetMuzzlesRot = Quaternion.LookRotation(_muzzleDirection[i]);
                    _muzzles[i].transform.rotation = Quaternion.Slerp(_muzzles[i].transform.rotation, targetMuzzlesRot, _rotationSpeed * Time.deltaTime);
                }
            }
        }

        if (!_startCooldown) return;

        // 警告レ－ザー
        for (int i = 0; i < _laserWarnings.Length; i++)
        {
            _shootingPoints[i] = _muzzles[i].transform.position;
            _laserWarnings[i].positionCount = 2;
            _laserWarnings[i].SetPosition(0, _shootingPoints[i]);
            _laserWarnings[i].SetPosition(1, _playerTransform.position);
        }

        float delta = Time.deltaTime;
        _currentFireCooldown -= delta;

        foreach (var laserWarning in _laserWarnings)
        {
            Color color = laserWarning.material.GetColor("_BaseColor");
            color.a = Mathf.Clamp01(color.a + delta / _maxFireCooldown);
            laserWarning.material.SetColor("_BaseColor", color);
        }

        if (_currentFireCooldown <= 0)
        {
            _startCooldown = false;
            _currentFireCooldown = _maxFireCooldown;

            foreach (var laserWarning in _laserWarnings)
            {
                Color color = laserWarning.material.GetColor("_BaseColor");
                color.a = 0;
                laserWarning.material.SetColor("_BaseColor", color);
            }

            Attack();
        }
    }

    //=================================== 攻撃処理 =====================================
    // 攻撃
    private void Attack()
    {
        // 外してもエネルギーは消費する
        int beforeValue = _currentEnergy;
        _currentEnergy -= _shotCost;

        // エネルギー不足は気合で乗り切る！
        if (_currentEnergy < 0) _currentEnergy = 0;

        // UIに反映
        if (_coroutines[(int)_energySliderType] != null) StopCoroutine(_coroutines[(int)_energySliderType]);
        _coroutines[(int)_energySliderType] = StartCoroutine(_gameController.UpdateSlider(_energySliderType, _currentEnergy, beforeValue, _maxEnergy));

        // レーザー攻撃
        if (_attackRayAsync != null) StopCoroutine(_attackRayAsync);
        _attackRayAsync = StartCoroutine(AttackRayAsync());

        // エネルギー自動回復開始
        if (_currentEnergy <= 0)
        {
            _readyToFire = false;

            if (_reGenerateEnergy != null) StopCoroutine(_reGenerateEnergy);
            _reGenerateEnergy = StartCoroutine(ReGenerateEnergy(CallType.Normal));
        }
    }

    /// <summary>
    /// レーザーを発射する
    /// </summary>
    private IEnumerator AttackRayAsync()
    {
        yield return new WaitForSeconds(0.2f);

        for (int i = 0; i < _isActive.Length; i++) _isActive[i] = true;

        for (int i = 0; i < _muzzles.Length; i++)
        {
            _traveledDistances[i] = 0f;
            _shootingPoints[i] = _muzzles[i].transform.position;
            _directions[i] = _muzzles[i].transform.forward;
            _currentPositions[i] = _shootingPoints[i];
        }

        for (int i = 0; i < _laserGlowLines.Length; i++)
        {
            _laserGlowLines[i].enabled = true;
            _laserGlowLines[i].positionCount = 2;
            _laserGlowLines[i].SetPosition(0, _shootingPoints[i]);
            _laserGlowLines[i].SetPosition(1, _shootingPoints[i]);

            _laserCoreLines[i].enabled = true;
            _laserCoreLines[i].positionCount = 2;
            _laserCoreLines[i].SetPosition(0, _shootingPoints[i]);
            _laserCoreLines[i].SetPosition(1, _shootingPoints[i]);
        }

        while (true)
        {
            if (_traveledDistances.Any(x => x >= _gunfireRange) || _isActive.All(j => j == false)) break;

            for (int i = 0; i < _muzzles.Length; i++)
            {
                // 速度がそのまま移動距離になる
                float step = _laserSpeed * Time.deltaTime;
                // 移動距離が上限を超えないようにする
                float moveDistance = Mathf.Min(step, _gunfireRange - _traveledDistances[i]);

                Ray ray = new Ray(_currentPositions[i], _directions[i]);
                RaycastHit[] hits = Physics.RaycastAll(ray, moveDistance);

                // 衝突したオブジェクトを距離順に並び替える
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                if (_isActive[i])
                {
                    foreach (RaycastHit hit in hits)
                    {
                        // 敵に当たった場合は貫通
                        if (hit.collider.transform.root.CompareTag("Enemy")) continue;

                        // プレイヤーに当たった場合
                        if (hit.collider.transform.root.CompareTag("Player"))
                        {
                            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
                            (bool isCritical, int resultDamage) = CalculateDamage(_laserShotMultiplier);

                            if (damageable != null) damageable.TakeDamage(DamageType.ElectronicDamage, resultDamage, 0f, isCritical);
                        }

                        // 敵以外に当たったらレーザーを停止
                        _isActive[i] = false;
                        _laserGlowLines[i].enabled = false;
                        _laserCoreLines[i].enabled = false;

                        break;
                    }
                }

                // 発射方角に対して打ったレイの移動量を加算
                _currentPositions[i] += _directions[i] * moveDistance;
                _traveledDistances[i] += moveDistance;

                // グラフィックに反映する
                if (_isActive[i]) UpdateLaserPosition(i, _shootingPoints[i], _currentPositions[i], _directions[i], _traveledDistances[i]);
            }

            yield return null;
        }

        // レーザーを非表示にする
        HideLaser();

        // クールタイム開始
        _startCooldown = true;
    }

    /// <summary>
    /// レーザーの表示位置を更新する
    /// </summary>
    private void UpdateLaserPosition(int index, Vector3 origin, Vector3 currentPosition, Vector3 direction, float traveledDistance)
    {
        // レーザーの後端位置
        Vector3 startPosition = currentPosition - direction * traveledDistance;

        // レーザーの前端位置
        _laserGlowLines[index].SetPosition(0, startPosition);
        _laserGlowLines[index].SetPosition(1, currentPosition);

        _laserCoreLines[index].SetPosition(0, startPosition);
        _laserCoreLines[index].SetPosition(1, currentPosition);
    }

    // 警告レーザーのの位置を初期化
    private void InitializeWarningLasersPosition()
    {
        // 警告レーザーの長さを初期化
        for (int i = 0; i < _laserWarnings.Length; i++)
        {
            _shootingPoints[i] = _muzzles[i].transform.position;
            _laserWarnings[i].positionCount = 2;
            _laserWarnings[i].SetPosition(0, _shootingPoints[i]);
            _laserWarnings[i].SetPosition(1, _shootingPoints[i]);
        }
    }

    // レーザーの非表示処理
    private void HideLaser()
    {
        // レーザーを非表示にする
        foreach (var laserGlowLine in _laserGlowLines)
        {
            laserGlowLine.enabled = false;
        }
        foreach (var laserCoreLine in _laserCoreLines)
        {
            laserCoreLine.enabled = false;
        }
    }

    //=================================== UIの追従処理 =====================================
    // UIに自身を追従させる
    private void UpdateSliderPosition()
    {
        // スライダーの追従処理
        Vector3 targetPosition = this.transform.position + Vector3.up * _sliderUpperOffset + _mainCamera.transform.transform.right * _sliderRightOffset;
        Vector3 screenPosition = _mainCamera.WorldToScreenPoint(targetPosition);
        _turretSlider.rectTransform.position = screenPosition;

        //// ダメージテキストの追従処理
        //targetPosition = this.transform.position + Vector3.up * _textUpperOffset + _mainCamera.transform.transform.right * _textRightOffset;
        //screenPosition = _mainCamera.WorldToScreenPoint(targetPosition);
        //_damageText.rectTransform.position = screenPosition;
    }

    //=================================== ダメージ計算処理・取得処理 =====================================
    // ダメージ計算式：ボス攻撃力 / 2 x ダメージ倍率 x (1 + 会心ダメージ)
    private (bool, int) CalculateDamage(float damageMultiplier)
    {
        bool isCritical = Random.value <= _currentCritRate;
        float finalDamage = _currentAtk * damageMultiplier * (isCritical ? (1 + _currentCritDamage) : 1.0f);
        return (isCritical, (int)finalDamage);
    }

    // ダメージを受け取る：(受けたダメージ - 防御力) x (1 - 耐性%)
    public void TakeDamage(DamageType damageType, int damageAmount, float toughnessStrippingValue, bool isCritical)
    {
        if (!isActiveAndEnabled) return;
        if (_turretShield.gameObject.activeSelf) return;
        if (_currentHp <= 0) return;

        // ダメージタイプに応じた耐性を取得する
        float targetResist = 0f;

        if (damageType == DamageType.PhysDamage) targetResist = _currentPhysResist;
        else if (damageType == DamageType.ElectronicDamage) targetResist = _currentElectronicResist;

        float baseDamage = Mathf.Max(damageAmount - _currentDef, 1f);
        int finalDamage = Mathf.RoundToInt(baseDamage * (1f - targetResist));
        finalDamage = Mathf.Max(finalDamage, 1);
        float reducedDamage = finalDamage;

        if (_currentToughnessValue > 0)
        {
            // ダメージ軽減
            reducedDamage = finalDamage * _damageReductionValue;

            if (!_toughnessIsCharging)
            {
                float beforeToughnessValue = _currentToughnessValue;

                // 靭性を削る
                _currentToughnessValue = Mathf.Max(_currentToughnessValue - toughnessStrippingValue, 0);

                // 靭性値をUIに反映する
                if (_updateToughnessSlider != null) StopCoroutine(_updateToughnessSlider);
                _updateToughnessSlider = StartCoroutine(_gameController.UpdateToughnessSlider(_toughnessSliderType, _currentToughnessValue, beforeToughnessValue, _maxToughnessValue));
            }
        }

        // 最終ダメージ量
        finalDamage = Mathf.RoundToInt(reducedDamage);

        // ダメージ量をテキストに視覚化
        if (_displayDamageText != null) _gameController.StopCoroutine( _displayDamageText);
        _displayDamageText = _gameController.StartCoroutine(_gameController.DisplayDamageText(_damageTextType, damageType, finalDamage, isCritical));

        int beforeValue = _currentHp;
        // HPの変動と死亡処理
        _currentHp -= finalDamage;
        _currentHp = Mathf.Max(_currentHp, 0);

        // UIに反映
        if (_coroutines[(int)_hpSliderType] != null) StopCoroutine(_coroutines[(int)_hpSliderType]);
        _coroutines[(int)_hpSliderType] = StartCoroutine(_gameController.UpdateSlider(_hpSliderType, _currentHp, beforeValue, _maxHp));

        if (_currentHp <= 0)
        {
            // _turretStandにアタッチされてる爆破エフェクトを実行


            // タレットを破壊
            BreakTurret();
            return;
        }

        // 靭性回復
        if (_currentToughnessValue <= 0 && !_toughnessIsCharging)
        {
            _toughnessIsCharging = true;
            StartCoroutine(ChargeToughnessValue());
        }
    }

    ////=================================== ダメージ量の視覚化 =====================================
    //// ダメージをテクストに表示
    //private IEnumerator DisplayDamageText(DamageType damageType, int damageAmount)
    //{
    //    float targetOffset = _textStartUpperOffset;
    //    float startOffset = _textStartUpperOffset / 1.4f;
    //    float elapsedTime = 0f;
    //    float duration = 0.12f;

    //    switch (damageType)
    //    {
    //        case DamageType.PhysDamage:
    //            // 文字サイズ
    //            _damageAttributeText.fontSize = 30f;

    //            // 色合い
    //            _damageAttributeText.colorGradient = new VertexGradient(
    //                new Color32(255, 100, 100, 255), // 左上
    //                new Color32(255, 100, 100, 255), // 右上
    //                new Color32(150, 0, 0, 255),     // 左下
    //                new Color32(150, 0, 0, 255)      // 右下
    //            );
    //            break;

    //        case DamageType.ElectronicDamage:
    //            // 文字サイズ
    //            _damageAttributeText.fontSize = 30f;

    //            // 色合い
    //            _damageAttributeText.colorGradient = new VertexGradient(
    //                new Color32(255, 100, 100, 255), // 左上
    //                new Color32(255, 100, 100, 255), // 右上
    //                new Color32(150, 0, 0, 255),     // 左下
    //                new Color32(150, 0, 0, 255)      // 右下
    //            );
    //            break;

    //        default:
    //            Debug.Log("対応する属性が存在しません");
    //            break;
    //    }

    //    _textUpperOffset = startOffset;
    //    _damageText.text = "" + damageAmount;
    //    _damageAttributeText.text = "" + _damageAttributeNames[(int)damageType];
    //    _damageText.gameObject.SetActive(true);
    //    _damageCanvasGroup.alpha = 1;

    //    while (elapsedTime < duration)
    //    {
    //        elapsedTime += Time.deltaTime;

    //        float t = elapsedTime / duration;

    //        // 徐々に加算量を小さくする
    //        _textUpperOffset = Mathf.Lerp(startOffset, targetOffset, t);

    //        yield return null;
    //    }

    //    _textUpperOffset = targetOffset;

    //    yield return new WaitForSeconds(0.5f);

    //    elapsedTime = 0f;

    //    while (elapsedTime < duration)
    //    {
    //        elapsedTime += Time.deltaTime;
    //        float t = elapsedTime / duration;

    //        _damageCanvasGroup.alpha = Mathf.Lerp(1f, 0f, t);
    //        yield return null;
    //    }

    //    _damageCanvasGroup.alpha = 0;
    //    _damageText.gameObject.SetActive(false);
    //    _displayDamageText = null;
    //}

    //=================================== 各ゲージの回復処理 =====================================
    // 靭性回復処理
    private IEnumerator ChargeToughnessValue()
    {
        yield return new WaitForSeconds(5f);

        float chargeAmount = _maxToughnessValue / 200f;

        while (_currentToughnessValue < _maxToughnessValue)
        {

            float beforeValue = _currentToughnessValue;
            _currentToughnessValue = Mathf.Min(_currentToughnessValue + chargeAmount, _maxToughnessValue);

            // 靭性値を UIに反映する
            if (_updateToughnessSlider != null) StopCoroutine(_updateToughnessSlider);
            _updateToughnessSlider = StartCoroutine(_gameController.UpdateToughnessSlider(_toughnessSliderType, _currentToughnessValue, beforeValue, _maxToughnessValue));

            yield return new WaitForSeconds(0.01f);
        }

        _currentToughnessValue = _maxToughnessValue;
        _toughnessIsCharging = false;
        _updateToughnessSlider = null;
    }

    // エネルギー回復処理
    private IEnumerator ReGenerateEnergy(CallType type)
    {
        if (type == CallType.Normal) yield return new WaitForSeconds(_energyRegenerationDelay);

        while (_currentEnergy < _maxEnergy)
        {
            int beforeValue = _currentEnergy;
            _currentEnergy += _energyReGenerateAmount;
            _currentEnergy = Mathf.Min(_currentEnergy, _maxEnergy);

            // UIに反映
            if (_coroutines[(int)_energySliderType] != null) StopCoroutine(_coroutines[(int)_energySliderType]);
            _coroutines[(int)_energySliderType] = StartCoroutine(_gameController.UpdateSlider(_energySliderType, _currentEnergy, beforeValue, _maxEnergy));

            yield return new WaitForSeconds(0.05f);
        }

        if (_turretShield.gameObject.activeSelf) _turretShield.gameObject.SetActive(false);

        _currentEnergy = _maxEnergy;
        _readyToFire = true;
    }

    //=================================== 破壊・復活処理 =====================================
    // 破壊処理
    private void BreakTurret()
    {
        _isDestroyed = true;
        if (_attackRayAsync != null) StopCoroutine(_attackRayAsync);
        InitializeWarningLasersPosition();
        HideLaser();

        // 爆発エフェクト


        _turretSlider.gameObject.SetActive(false);
        _turretCollider.enabled = false;
        _readyToFire = false;
        this.gameObject.SetActive(false);

        _gameController.StartCoroutine(ReGenerateTurret(_turretType, _energySliderType));
    }

    // タレットの復活処理
    public IEnumerator ReGenerateTurret(TurretType turretType, SliderType energySliderType)
    {
        yield return new WaitForSeconds(_turretReGenerationDelay);

        if (_generateTurretAsync != null) StopCoroutine(_generateTurretAsync);
        _generateTurretAsync = _gameController.StartCoroutine(GenerateTurretAsync());
    }

    //=================================== アニメーション処理 =====================================
    /// <summary>
    /// タレット生成時のアニメーション処理（実行は GameController側で行う！）
    /// </summary>
    public IEnumerator GenerateTurretAsync()
    {
        _isDestroyed = false;
        _turretSlider.gameObject.SetActive(true);
        _turretShield.gameObject.SetActive(true);

        // HP回復
        _currentHp = _maxHp;
        if (_coroutines[(int)_hpSliderType] != null) StopCoroutine(_coroutines[(int)_hpSliderType]);
        _coroutines[(int)_hpSliderType] = _gameController.StartCoroutine(_gameController.UpdateSlider(_hpSliderType, _currentHp, 1, _maxHp));

        // 靭性値をUIに反映する
        _currentToughnessValue = _maxToughnessValue;
        if (_updateToughnessSlider != null) StopCoroutine(_updateToughnessSlider);
        _updateToughnessSlider = _gameController.StartCoroutine(_gameController.UpdateToughnessSlider(_toughnessSliderType, _currentToughnessValue, _currentToughnessValue, _maxToughnessValue));

        // エネルギー量を 1 にする
        _currentEnergy = 1;
        if (_coroutines[(int)_energySliderType] != null) StopCoroutine(_coroutines[(int)_energySliderType]);
        _coroutines[(int)_energySliderType] = _gameController.StartCoroutine(_gameController.UpdateSlider(_energySliderType, _currentEnergy, 1, _maxEnergy));

        float duration = 0.5f;
        float elapsedTime = 0f;

        _readyToFire = false;
        _currentFireCooldown = _maxFireCooldown;

        this.gameObject.SetActive(true);

        // 頭部の初期角度
        Quaternion startRot = Quaternion.Euler(-90f, _turretHead.transform.localEulerAngles.y, _turretHead.transform.localEulerAngles.z);
        Quaternion targetRot = Quaternion.identity;
        _turretHead.transform.localRotation = startRot;

        // 取付部位の初期位置
        Vector3 mountPos = _turretMount.transform.localPosition;
        Vector3 startPos = new Vector3(mountPos.x, mountPos.y - 3, mountPos.z);
        Vector3 targetPos = _turretMount.transform.localPosition;
        _turretMount.transform.localPosition = startPos;

        // 頭部の取付部位を上げる
        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.Clamp01(elapsedTime / duration);

            _turretMount.transform.localPosition = Vector3.Lerp(startPos, targetPos, t);
            yield return null;
        }

        _turretMount.transform.localPosition = targetPos;
        elapsedTime = 0f;

        // タレットの頭部を回転
        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.Clamp01(elapsedTime / duration);

            _turretHead.transform.localRotation = Quaternion.Lerp(startRot, targetRot, t);
            yield return null;
        }

        _turretHead.transform.localRotation = targetRot;

        _turretCollider.enabled = true;

        // エネルギー充填
        if (_reGenerateEnergy != null) StopCoroutine(_reGenerateEnergy);
        _reGenerateEnergy = StartCoroutine(ReGenerateEnergy(CallType.Performance));
    }

    /// <summary>
    /// タレットを非表示にする
    /// </summary>
    public void TurretSetFalse()
    {
        this.gameObject.SetActive(false);
    }

    //=================================== システム停止処理 =====================================
    private void StopTurret()
    {
        // コルーチンをすべて停止
        StopAllCoroutines();

        // レーザーを非表示
        HideLaser();

        // 警告レーザーを非表示
        foreach (var laser in _laserWarnings)
        {
            laser.enabled = false;
        }

        // 動作フラグをOFF
        _readyToFire = false;
        _startCooldown = false;

        // スライダーを非表示
        _turretSlider.gameObject.SetActive(false);
    }
}
