using Microsoft.AspNetCore.Http.Connections;

namespace Lander.src.Modules.Communication.Hubs;

/// <summary>How the chat and notification hub keeps a connection tied to a valid sign-in.</summary>
public static class ChatHubOptions
{
    public static void Configure(HttpConnectionDispatcherOptions options)
    {
        // The client renews the access token over the open connection before it runs out. ASP.NET Core
        // refuses a renewed token of another user itself (403), so the connection never changes hands.
        options.EnableAuthenticationRefresh = true;
        // A token that runs out without being renewed (signed out, account blocked) ends the connection.
        options.CloseOnAuthenticationExpiration = true;
    }
}
