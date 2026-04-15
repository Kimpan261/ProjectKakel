using Microsoft.AspNetCore.Authorization;

namespace ProjectKakel.Authorization
{
    /// <summary>
    /// Authorization requirement that checks the requesting user is the owner of the requested resource,
    /// or holds an elevated role (Admin or Manager).
    /// </summary>
    public class ResourceOwnerRequirement : IAuthorizationRequirement
    {
        // Marker class — the handler encapsulates all the policy logic.
    }
}
