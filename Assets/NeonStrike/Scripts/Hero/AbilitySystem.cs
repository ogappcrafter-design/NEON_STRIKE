// Assets/Scripts/Hero/AbilitySystem.cs
using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class AbilitySystem : NetworkBehaviour
{
    public AbilityData[] abilities = new AbilityData[4];
    private bool[] isOnCooldown;

    void Start()
    {
        if (abilities == null) abilities = new AbilityData[0];
        isOnCooldown = new bool[abilities.Length];
    }

    public void AttemptCastAbility(int index)
    {
        if (index < 0 || index >= abilities.Length) return;
        if (abilities[index] == null) return;
        if (!IsOwner) return;

        BaseHero hero = GetComponent<BaseHero>();
        if (hero == null) return;

        if (!isOnCooldown[index] && hero.currentMP.Value >= abilities[index].manaCost)
        {
            ExecuteAbilityServerRpc(index);
        }
    }

    [ServerRpc]
    void ExecuteAbilityServerRpc(int index)
    {
        BaseHero hero = GetComponent<BaseHero>();
        if (hero == null) return;
        if (isOnCooldown[index]) return;
        if (hero.currentMP.Value < abilities[index].manaCost) return;

        hero.currentMP.Value -= abilities[index].manaCost;
        StartCoroutine(CooldownRoutine(index));

        if (abilities[index].projectilePrefab != null)
        {
            Vector3 spawnPos = transform.position + transform.forward * 1.5f + Vector3.up * 1f;
            GameObject projectile = Instantiate(abilities[index].projectilePrefab, spawnPos, transform.rotation);

            NetworkObject netObj = projectile.GetComponent<NetworkObject>();
            if (netObj != null)
                netObj.Spawn();

            ProjectileMover mover = projectile.GetComponent<ProjectileMover>();
            if (mover != null)
            {
                mover.Initialize(
                    transform.forward,
                    gameObject,
                    abilities[index].projectileSpeed,
                    abilities[index].projectileLifetime,
                    abilities[index].damage
                );
            }
        }
    }

    IEnumerator CooldownRoutine(int index)
    {
        isOnCooldown[index] = true;
        yield return new WaitForSeconds(abilities[index].cooldown);
        isOnCooldown[index] = false;
    }
}
