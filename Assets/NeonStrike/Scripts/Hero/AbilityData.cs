// Assets/Scripts/Hero/AbilityData.cs
using UnityEngine;

[CreateAssetMenu(fileName = "NewAbility", menuName = "WE WHO REMAIN/Ability Data")]
public class AbilityData : ScriptableObject
{
    public string abilityName = "Ability";
    public float cooldown = 3f;
    public float manaCost = 20f;
    public GameObject projectilePrefab;
    public float projectileSpeed = 15f;
    public float projectileLifetime = 3f;
    public float damage = 30f;
}
