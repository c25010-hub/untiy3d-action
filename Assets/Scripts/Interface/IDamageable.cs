public enum DamageType
{
    PhysDamage = 0,
    ElectronicDamage = 1,
    CriticalDamage = 2,
}

public interface IDamageable
{
    // ƒ_ƒ[ƒW‚ğó‚¯æ‚éŠÖ”
    void TakeDamage(DamageType damageType, int Damage, float toughnessStrippingValue, bool isCritical);
}