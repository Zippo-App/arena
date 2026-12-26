using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;

namespace Arena.Online
{
    /// <summary>
    /// The anonymous account that rooms and friends share. It stays on this PC: on another one the player
    /// gets a new account, with another name and no friends.
    /// </summary>
    public sealed class OnlineAccount
    {
        private Task _signIn;

        /// <summary>Shared by requests that overlap, and tried again after a failure.</summary>
        public Task SignInOnce()
        {
            if (_signIn == null || _signIn.IsFaulted || _signIn.IsCanceled) _signIn = SignIn();
            return _signIn;
        }

        private static async Task SignIn()
        {
            await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
    }
}
