using System.Collections.Generic;
using UnityEngine;

public enum BossHitBoxType
{
    Attack1 = 0,
    Attack2 = 1,
    Attack3 = 2
}

public class BossHitBox : MonoBehaviour
{
    [SerializeField] private BossHitBoxType _hitBoxType;
    [SerializeField] private BossController _bossController;
    [SerializeField] private BossDataSO _bossData;
    [SerializeField] private Collider _collider;
    private float _damageMultiplier;

    // 攻撃時の対象のID
    private HashSet<int> _hitEnemies = new HashSet<int>();

    private void Awake()
    {
        // 攻撃倍率を定める
        switch (_hitBoxType)
        {
            case BossHitBoxType.Attack1:
                _damageMultiplier = _bossData.AttackMultiplier1;
                break;

            case BossHitBoxType.Attack2:
                _damageMultiplier = _bossData.AttackMultiplier2;
                break;

            case BossHitBoxType.Attack3:
                _damageMultiplier = _bossData.AttackMultiplier3;
                break;

            default:
                Debug.LogError("選択した倍率が存在しません");
                break;
        }

        HitBoxOff();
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
        if (other.transform.root.CompareTag("Player"))
        {
            int enemyID = other.transform.root.gameObject.GetInstanceID();

            if (_hitEnemies.Add(enemyID))
            {
                IDamageable damageable = other.GetComponentInParent<IDamageable>();

                if (damageable != null)
                {
                    (bool isCritical, int damage) = _bossController.CalculateDamage(_damageMultiplier);
                    damageable.TakeDamage (DamageType.PhysDamage, damage, 0f, isCritical);
                }
            }
        }
    }
}
