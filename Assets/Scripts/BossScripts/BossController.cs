using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BossController : MonoBehaviour, IDamageable
{
    //=================================== ステータス (Max値) =====================================
    private int _maxHp;
    private int _maxAtk;
    private int _maxDef;

    private float _maxPhysResist;      // 物理耐性
    private float _maxElectronicResist;// 電子耐性

    private float _maxCritRate;  // 0.0～1.0で管理 (0.05 = 5%)
    private float _maxCritDamage;// 0.5 = 50%

    // NOTE:クラス内で格納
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
    private float _currentToughnessValue;// 靭性値

    //=================================== フィールド =====================================
    [SerializeField] private DamageTextType _damageTextType;

    [SerializeField] private GameController _gameController;
    [SerializeField] private BossDataSO _bossData;
    [SerializeField] private BossHitBox[] _hitBoxes = new BossHitBox[3];
    [SerializeField] private Animator _bossAnimator;
    [SerializeField] private Transform _playerTransform;
    public Transform PlayerTransform => _playerTransform;

    private Coroutine _selectAttackPattern, _updateToughnessSlider, _displayDamageText;

    private string[] _bossAttackPatterns = new string[6]
    {
        "Attack1",
        "Attack2",
        "Attack3",
        "Pattern1",
        "Pattern2",
        "Pattern3"
    };

    // 攻撃時の対象のID
    private HashSet<int> _hitPlayer = new HashSet<int>();

    // SliderTypの容量に合わせる
    private Coroutine[] _coroutines = new Coroutine[System.Enum.GetValues(typeof(SliderType)).Length];

    private float _damageReductionValue = 0.35f ;// 靭性によるダメージ軽減量
    private float _attackRecastTime = 3;
    private float _rotateSpeed = 1.5f;
    private float _maxRotateAngle = 15f;

    private bool _toughnessIsCharging = false;
    private bool _defeated = false;
    public bool Bossdefeated => _defeated;

    private Quaternion _defaultRotation;

    private void Awake()
    {
        //  ステータスをセット
        SetStatus();

        // 現在の角度を初期角度として格納
        _defaultRotation = transform.rotation;
    }

    void Update()
    {
        if (_defeated) return;

        // プレイヤーを追従する回転制御
        LookAtPlayer();
    }

    //=================================== 初期処理 =====================================
    // ステータスをセット
    private void SetStatus()
    {
        int _stageLevel = PlayerPrefs.GetInt("StageLevel", 10);
        float _stageLevelMultiplier = PlayerPrefs.GetFloat("StageLevelMultiplier", 0.2f);

        int _hp = PlayerPrefs.GetInt("BossHp", _bossData.BaseHp);   // HP
        int _atk = PlayerPrefs.GetInt("BossAtk", _bossData.BaseAtk);// 攻撃力
        int _def = PlayerPrefs.GetInt("BossDef", _bossData.BaseDef);// 防御力

        float _physResist = PlayerPrefs.GetFloat("BossPhysResist", _bossData.BasePhysResist);                  // 物理耐性
        float _electronicResist = PlayerPrefs.GetFloat("BossElectronicResist", _bossData.BaseElectronicResist);// 電子耐性
        float _critRate = PlayerPrefs.GetFloat("BossCritRate", _bossData.BaseCritRate);      // 会心率
        float _critDamage = PlayerPrefs.GetFloat("BossCritDamage", _bossData.BaseCritDamage);// 会心ダメージ

        // Max
        _maxHp = _hp;
        _maxAtk = _atk;
        _maxDef = _def;
        _maxPhysResist = _physResist;    // 物理耐性
        _maxElectronicResist = _electronicResist;// エネルギー耐性
        _maxCritRate = _critRate;
        _maxCritDamage = _critDamage;

        // 現在値
        _currentHp = _maxHp;
        _currentAtk = _maxAtk;
        _currentDef = _maxDef;
        _currentPhysResist = _maxPhysResist;
        _currentElectronicResist = _maxElectronicResist;
        _currentCritRate = _maxCritRate;
        _currentCritDamage = _maxCritDamage;

        //靭性値
        _maxToughnessValue = _hp * 0.8f;
        _currentToughnessValue = _maxToughnessValue;

        // HPをUIに反映する
        _coroutines[(int)SliderType.BossHpSlider] = StartCoroutine(_gameController.UpdateSlider(SliderType.BossHpSlider, _currentHp, _currentHp, _maxHp));

        // 靭性値をUIに反映する
        _updateToughnessSlider = StartCoroutine(_gameController.UpdateToughnessSlider(ToughnessSliderType.BossToughnessSlider, _currentToughnessValue, _currentToughnessValue, _maxToughnessValue));
    }

    //=================================== イベント関数 =====================================
    /// <summary>
    /// 攻撃 1
    /// </summary>
    public void Attack1()
    {
        _hitBoxes[0].HitBoxOn();
    }

    /// <summary>
    /// 攻撃 2
    /// </summary>
    public void Attack2()
    {
        _hitBoxes[1].HitBoxOn();
    }

    /// <summary>
    /// 攻撃 3
    /// </summary>
    public void Attack3()
    {
        _hitBoxes[2].HitBoxOn();
    }

    /// <summary>
    /// 攻撃 4
    /// </summary>
    public void Attack4()
    {

    }

    /// <summary>
    /// 攻撃用コライダーをすべて OFF
    /// </summary>
    public void AttackColliderAllOff()
    {
        foreach (var hitBoxes in _hitBoxes)
        {
            hitBoxes.HitBoxOff();
        }
    }

    /// <summary>
    /// リキャストタイムに入り、そのまま次の攻撃につなげる
    /// </summary>
    public void StartNextAttack()
    {
        if (_defeated) return;
        if (_selectAttackPattern == null) _selectAttackPattern = StartCoroutine(SelectAttackPattern());
    }

    //=================================== ボスの回転制御処理 =====================================
    // 回転制御
    private void LookAtPlayer()
    {
        // プレイヤーへの方向を取得
        Vector3 direction = _playerTransform.position - transform.position;

        // 上下方向の回転を防ぐ
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.0001f) return;

        // 基準方向から見たプレイヤーの方向に変換
        Vector3 localDirection = Quaternion.Inverse(_defaultRotation) * direction;

        // 左右の角度を取得
        float angle = Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg;

        // 回転角度を制限
        angle = Mathf.Clamp(angle, -_maxRotateAngle, _maxRotateAngle);

        // 基準角度に制限した回転を加える
        Quaternion targetRotation = _defaultRotation * Quaternion.Euler(0f, angle, 0f);

        // 現在の角度と目標角度の差を取得
        float angleDifference = Mathf.DeltaAngle(
            transform.eulerAngles.y,
            targetRotation.eulerAngles.y
        );

        // 差分を少しずつ加算
        float rotation = angleDifference * _rotateSpeed * Time.deltaTime;

        // Y軸を回転
        transform.Rotate(0f, rotation, 0f);
    }

    //=================================== ボスの攻撃制御処理 =====================================
    // 攻撃パターンを管理
    private IEnumerator SelectAttackPattern()
    {
        yield return new WaitForSeconds(_attackRecastTime);

        if (!_defeated)
        {
            int patternType = Random.Range(0, _bossAttackPatterns.Length);
            _bossAnimator.SetTrigger(_bossAttackPatterns[patternType]);
        }

        _selectAttackPattern = null;
    }

    //=================================== ダメージ計算処理・取得処理 =====================================
    // ダメージ計算式：基礎攻撃力 x ダメージ倍率 x (1 + 会心ダメージ)
    public (bool, int) CalculateDamage(float damageMultiplier)
    {
        bool isCritical = Random.value <= _currentCritRate;
        float finalDamage = _currentAtk * damageMultiplier * (isCritical ? (1 + _currentCritDamage) : 1.0f);
        return (isCritical, (int)finalDamage);
    }

    // ダメージを受け取る：(受けたダメージ - 防御力) x (1 - 耐性%)
    public void TakeDamage(DamageType damageType, int damage, float toughnessStrippingValue, bool isCritical)
    {
        if (!isActiveAndEnabled) return;
        if (_currentHp <= 0) return;

        // ダメージタイプに応じた耐性を取得する
        float targetResist = 0f;

        if (damageType == DamageType.PhysDamage) targetResist = _currentPhysResist;
        else if (damageType == DamageType.ElectronicDamage) targetResist = _currentElectronicResist;

        float baseDamage = Mathf.Max(damage - _currentDef, 1f);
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
                _updateToughnessSlider = StartCoroutine(_gameController.UpdateToughnessSlider(ToughnessSliderType.BossToughnessSlider, _currentToughnessValue, beforeToughnessValue, _maxToughnessValue));
            }
        }

        // 最終ダメージ量
        finalDamage = Mathf.RoundToInt(reducedDamage);

        // ダメージ量をテキストに視覚化
        if (_displayDamageText != null) _gameController.StopCoroutine(_displayDamageText);
        _displayDamageText = _gameController.StartCoroutine(_gameController.DisplayDamageText(_damageTextType, damageType, finalDamage, isCritical));

        int beforeValue = _currentHp;
        // HPの変動と死亡処理
        _currentHp -= finalDamage;
        _currentHp = Mathf.Max(_currentHp, 0);

        // ボスのHP量をUIに反映する（GameController に通知を送る）
        if (_coroutines[(int)SliderType.BossHpSlider] != null) StopCoroutine(_coroutines[(int)SliderType.BossHpSlider]);
        _coroutines[(int)SliderType.BossHpSlider] = StartCoroutine(_gameController.UpdateSlider(SliderType.BossHpSlider, _currentHp, beforeValue, _maxHp));

        if (_currentHp == 0)
        {
            Defeated();
            return;
        }

        // 靭性回復
        if (_currentToughnessValue <= 0 && !_toughnessIsCharging)
        {
            _toughnessIsCharging = true;
            StartCoroutine(ChargeToughnessValue());
        }
    }

    //=================================== 靭性回復処理 =====================================
    // 靭性回復処理
    private IEnumerator ChargeToughnessValue()
    {
        yield return new WaitForSeconds(5f);

        float chargeAmount = _maxToughnessValue / 100f;

        while (_currentToughnessValue < _maxToughnessValue)
        {
            
            float beforeValue = _currentToughnessValue;
            _currentToughnessValue = Mathf.Min(_currentToughnessValue + chargeAmount, _maxToughnessValue);

            // 靭性値を UIに反映する
            if (_updateToughnessSlider != null) StopCoroutine(_updateToughnessSlider);
            _updateToughnessSlider = StartCoroutine(_gameController.UpdateToughnessSlider(ToughnessSliderType.BossToughnessSlider, _currentToughnessValue, beforeValue, _maxToughnessValue));

            yield return new WaitForSeconds(0.01f);
        }

        _currentToughnessValue = _maxToughnessValue;
        _toughnessIsCharging = false;
    }

    //=================================== リタイア処理 =====================================
    // リタイア演出実行関数
    private void Defeated()
    {
        _defeated = true;
        _bossAnimator.SetTrigger("Death");
        AttackColliderAllOff();
        _gameController.GameSet(BattleResult.Win);// GameControllerに通知を出す
    }
}
