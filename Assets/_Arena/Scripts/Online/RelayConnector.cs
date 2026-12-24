using System;
using System.Threading;
using System.Threading.Tasks;
using Arena.Core;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace Arena.Online
{
    /// <summary>
    /// Opens and enters rooms through Unity Relay, so players do not have to configure their router.
    /// The room code is the join code of the relay. Players sign in anonymously.
    /// </summary>
    public sealed class RelayConnector : IRoomConnector
    {
        /// <summary>Encrypted UDP.</summary>
        private const string Protocol = "dtls";

        private Task _signIn;

        public async Task<HostedRoom> HostAsync(int maxGuests, CancellationToken cancellation)
        {
            try
            {
                await SignInOnce();
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxGuests);
                string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

                cancellation.ThrowIfCancellationRequested();
                return new HostedRoom(RoomCode.Normalize(code), RelayLink.Host(allocation.ToRelayServerData(Protocol)));
            }
            catch (Exception error) when (!(error is OperationCanceledException))
            {
                throw Explain(error);
            }
        }

        public async Task<INetworkLink> JoinAsync(string code, CancellationToken cancellation)
        {
            try
            {
                await SignInOnce();
                JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(code);

                cancellation.ThrowIfCancellationRequested();
                return RelayLink.Join(allocation.ToRelayServerData(Protocol));
            }
            catch (Exception error) when (!(error is OperationCanceledException))
            {
                throw Explain(error);
            }
        }

        /// <summary>Shared by requests that overlap, and tried again after a failure.</summary>
        private Task SignInOnce()
        {
            if (_signIn == null || _signIn.IsFaulted || _signIn.IsCanceled) _signIn = SignIn();
            return _signIn;
        }

        private static async Task SignIn()
        {
            await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private static RoomConnectionException Explain(Exception error)
        {
            // The player reads a short message; the details are for whoever has to fix the problem.
            Debug.LogWarning($"[Arena] Connessione online non riuscita: {error.Message}");
            return new RoomConnectionException(ReasonOf(error), error);
        }

        private static LobbyResult ReasonOf(Exception error)
        {
            switch (error)
            {
                case RelayServiceException relay when relay.Reason == RelayExceptionReason.JoinCodeNotFound
                                                   || relay.Reason == RelayExceptionReason.EntityNotFound
                                                   || relay.Reason == RelayExceptionReason.InvalidRequest:
                    return LobbyResult.RoomNotFound;
                case RelayServiceException relay when relay.Reason == RelayExceptionReason.NetworkError
                                                   || relay.Reason == RelayExceptionReason.RequestTimeOut:
                case RequestFailedException request when request.ErrorCode == CommonErrorCodes.TransportError
                                                      || request.ErrorCode == CommonErrorCodes.Timeout:
                    return LobbyResult.ConnectionFailed;
                case RequestFailedException _:
                case ServicesInitializationException _:
                    return LobbyResult.OnlineUnavailable;
                default:
                    return LobbyResult.ConnectionFailed;
            }
        }
    }
}
