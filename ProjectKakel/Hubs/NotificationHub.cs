using Microsoft.AspNetCore.SignalR;
using System.Threading.Tasks;

namespace ProjectKakel.Hubs
{
    public class NotificationHub : Hub
    {
        // Clients can connect to this Hub. 
        // We will push messages from the server dynamically without needing client-to-server methods here.
        public async Task SendMessage(string user, string message)
        {
            await Clients.All.SendAsync("ReceiveNotification", user, message);
        }
    }
}
