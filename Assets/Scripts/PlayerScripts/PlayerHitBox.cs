using System.Collections.Generic;
using UnityEngine;

public enum HitBoxType
{
    FirstStrikeMultiplier = 0,
    SecondStrikeMultiplier = 1,
    ThirdStrikeMultiplier = 2,
}

public class PlayerHitBox : MonoBehaviour
{
    [SerializeField] private HitBoxType _hitBoxType;
    [SerializeField] private PlayerController _playerController;
    [SerializeField] private PlayerDataSO _playerData;
    [SerializeField] private Collider _collider;

    float _toughnessStrippingValue;
    private float _damageMultiplier;

    // 攻撃時の対象のID
    private HashSet<int> _hitEnemies = new HashSet<int>();
    
    public DamageType DamageType = DamageType.PhysDamage;

    private void Awake()
    {
        // 攻撃倍率を定める
        switch (_hitBoxType)
        {
            case HitBoxType.FirstStrikeMultiplier:
                _damageMultiplier = _playerData.FirstShotMultiplier;
                break;

            case HitBoxType.SecondStrikeMultiplier:
                _damageMultiplier = _playerData.SecondStrikeMultiplier;
                break;

            case HitBoxType.ThirdStrikeMultiplier:
                _damageMultiplier = _playerData.ThirdStrikeMultiplier;
                break;

            default:
                Debug.LogError("選択した倍率が存在しません");
                break;
        }
        
        HitBoxOff();
    }

    /// <summary>
    /// 削靭値をヒットボックスに与える
    /// </summary>
    public void SetToughnessStrippingValue(float value)
    {
        _toughnessStrippingValue = value;
    }

    /// <summary>
    /// ヒットボックスを有効化
    /// </summary>
    public void HitBoxOn()
    {
        _hitEnemies.Clear();
        _collider.enabled = true;
    }

    /// <summary>
    /// ヒットボックスを無効化
    /// </summary>
    public void HitBoxOff()
    {
        _collider.enabled = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.transform.root.CompareTag("Enemy"))
        {
            int enemyID = other.transform.root.gameObject.GetInstanceID();

            if (_hitEnemies.Add(enemyID))
            {
                IDamageable damageable = other.GetComponentInParent<IDamageable>();

                if (damageable != null)
                {
                    (bool isCritical, int damage) = _playerController.CalculateDamage(_damageMultiplier);
                    damageable.TakeDamage(DamageType, damage, _toughnessStrippingValue, isCritical);

                    // エネルギー回復
                    _playerController.ChargeEnergy(_hitBoxType);
                }
            }
        }
    }
}
