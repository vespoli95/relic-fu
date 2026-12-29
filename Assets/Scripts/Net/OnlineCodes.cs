using System;
using System.Threading.Tasks;
using RelicRumble.Config;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace RelicRumble.Net
{
    /// <summary>A problem to show the player, in words meant for them.</summary>
    public sealed class OnlineException : Exception
    {
        public OnlineException(string message) : base(message) { }
    }

    /// <summary>Turns invite codes into connections. The playtest swaps in one that stays on this PC.</summary>
    public interface IOnlineCodes
    {
        Task<OnlineRoute> Create(int guests);
        Task<OnlineRoute> Join(string code);
    }

    /// <summary>Unity Relay passes messages between players, so nobody has to change router settings.</summary>
    public sealed class RelayCodes : IOnlineCodes
    {
        private const string Encrypted = "dtls";

        private static async Task SignIn()
        {
            // Set by linking the project under Edit > Project Settings > Services.
            if (string.IsNullOrEmpty(Application.cloudProjectId))
                throw new OnlineException("Online play isn't set up in this build yet.");
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
            // The privacy page shows it, because Unity needs it to find someone's data.
            if (PersonalSettings.Current.onlineId == AuthenticationService.Instance.PlayerId) return;
            PersonalSettings.Current.onlineId = AuthenticationService.Instance.PlayerId;
            PersonalSettings.Save();
        }

        public async Task<OnlineRoute> Create(int guests)
        {
            await SignIn();
            var allocation = await RelayService.Instance.CreateAllocationAsync(guests);
            string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            return new OnlineRoute { Code = code, Relay = AllocationUtils.ToRelayServerData(allocation, Encrypted) };
        }

        public async Task<OnlineRoute> Join(string code)
        {
            await SignIn();
            try
            {
                var allocation = await RelayService.Instance.JoinAllocationAsync(code);
                return new OnlineRoute { Code = code, Relay = AllocationUtils.ToRelayServerData(allocation, Encrypted) };
            }
            catch (RelayServiceException e) when (e.Reason == RelayExceptionReason.JoinCodeNotFound ||
                e.Reason == RelayExceptionReason.EntityNotFound || e.Reason == RelayExceptionReason.InvalidRequest ||
                e.Reason == RelayExceptionReason.InvalidArgument)
            {
                throw new OnlineException(OnlineRoom.NoSuchGame);
            }
        }
    }
}
