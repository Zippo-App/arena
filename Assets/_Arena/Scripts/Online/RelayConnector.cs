using System;
using System.Threading;
using System.Threading.Tasks;
using Arena.Core;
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
        /// <summary>Without a limit, services that do not answer would leave the player waiting for minutes.</summary>
        private const int ServicesTimeoutMilliseconds = 20000;

        private readonly OnlineAccount _account;

        public RelayConnector(OnlineAccount account) => _account = account;

        public async Task<HostedRoom> HostAsync(int maxGuests, CancellationToken cancellation)
        {
            try
            {
                (Allocation allocation, string code) = await InTime(OpenAllocation(maxGuests));

                cancellation.ThrowIfCancellationRequested();
                return new HostedRoom(
                    RoomCode.Normalize(code), RelayLink.Host(protocol => allocation.ToRelayServerData(protocol)));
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
                JoinAllocation allocation = await InTime(EnterAllocation(code));

                cancellation.ThrowIfCancellationRequested();
                return RelayLink.Join(protocol => allocation.ToRelayServerData(protocol));
            }
            catch (Exception error) when (!(error is OperationCanceledException))
            {
                throw Explain(error);
            }
        }

        private async Task<(Allocation, string)> OpenAllocation(int maxGuests)
        {
            await _account.SignInOnce();
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxGuests);
            return (allocation, await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId));
        }

        private async Task<JoinAllocation> EnterAllocation(string code)
        {
            await _account.SignInOnce();
            return await RelayService.Instance.JoinAllocationAsync(code);
        }

        private static async Task<T> InTime<T>(Task<T> request)
        {
            if (await Task.WhenAny(request, Task.Delay(ServicesTimeoutMilliseconds)) != request)
                throw new TimeoutException("i servizi online non hanno risposto in tempo");
            return await request;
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
