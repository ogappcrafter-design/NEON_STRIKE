// Assets/NeonStrike/Scripts/Core/NeonRelay.cs
// We Who Remain — play a friend over the internet with a join code (Unity Relay).
//
// Host:  HostAsync() reserves a Relay slot, points the UnityTransport at it and returns a short code
//        (like "K7QX2M") to send to the friend. Then call NetworkManager.StartHost().
// Guest: JoinAsync(code) points the UnityTransport at the host's slot. Then call StartClient().
//
// No IP addresses, no port forwarding, works on mobile data. Needs the project linked to a Unity Gaming
// Services project with Relay switched on (free tier); until then both calls fail with a clear message.

using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

public static class NeonRelay
{
    /// <summary>Players who can join the host: 1 = you vs one friend, bots fill the rest of both teams.</summary>
    public const int MaxGuests = 1;

    static async Task SignInAsync()
    {
        if (string.IsNullOrEmpty(Application.cloudProjectId))
            throw new InvalidOperationException("NOT_LINKED");
        if (UnityServices.State != ServicesInitializationState.Initialized)
            await UnityServices.InitializeAsync();
        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();   // no account needed
    }

    /// <summary>Reserve a slot and return the code your friend types in.</summary>
    public static async Task<string> HostAsync()
    {
        await SignInAsync();
        Allocation allocation = await RelayService.Instance.CreateAllocationAsync(MaxGuests);
        string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
        Transport().SetRelayServerData(new RelayServerData(allocation, "dtls"));
        return code;
    }

    /// <summary>Connect the transport to the host who made <paramref name="code"/>.</summary>
    public static async Task JoinAsync(string code)
    {
        await SignInAsync();
        JoinAllocation join = await RelayService.Instance.JoinAllocationAsync(Clean(code));
        Transport().SetRelayServerData(new RelayServerData(join, "dtls"));
    }

    /// <summary>Codes are case-insensitive and people paste them with spaces; tidy them up.</summary>
    public static string Clean(string code) => (code ?? "").Trim().Replace(" ", "").Replace("-", "").ToUpperInvariant();

    /// <summary>A message a player can act on, from whatever went wrong.</summary>
    public static string Friendly(Exception e)
    {
        var inner = e is AggregateException agg && agg.InnerException != null ? agg.InnerException : e;
        string msg = inner?.Message ?? "";
        if (msg.Contains("NOT_LINKED"))
            return "Online play isn't switched on in this build yet.";
        if (msg.IndexOf("join code", StringComparison.OrdinalIgnoreCase) >= 0 ||
            msg.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0)
            return "No game with that code. Check it, or ask your friend for a new one.";
        if (msg.IndexOf("network", StringComparison.OrdinalIgnoreCase) >= 0 ||
            msg.IndexOf("connect", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Couldn't reach the server. Check your internet and try again.";
        Debug.LogWarning("[NeonRelay] " + inner);
        return "Couldn't set up the online game. Try again in a moment.";
    }

    static UnityTransport Transport() => NetworkManager.Singleton.GetComponent<UnityTransport>();
}
