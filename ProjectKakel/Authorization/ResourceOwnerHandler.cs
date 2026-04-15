using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace ProjectKakel.Authorization
{
    /// <summary>
    /// Authorizes a user to access a resource only if:
    ///   (a) they are the resource owner (ClaimTypes.NameIdentifier == ownerUserId), OR
    ///   (b) they hold the "Admin" or "Manager" role.
    ///
    /// Usage in a controller:
    /// <code>
    ///   var result = await _authorizationService.AuthorizeAsync(User, ownerId, "ResourceOwner");
    ///   if (!result.Succeeded) return Forbid();
    /// </code>
    /// </summary>
    public class ResourceOwnerHandler : AuthorizationHandler<ResourceOwnerRequirement, string>
    {
        private static readonly string[] ElevatedRoles = ["Admin", "Manager"];

        protected override Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            ResourceOwnerRequirement requirement,
            string ownerUserId)
        {
            var currentUserId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (currentUserId == null) return Task.CompletedTask;

            // Owner match
            if (currentUserId == ownerUserId)
            {
                context.Succeed(requirement);
                return Task.CompletedTask;
            }

            // Elevated role bypass
            if (ElevatedRoles.Any(role => context.User.IsInRole(role)))
            {
                context.Succeed(requirement);
            }

            return Task.CompletedTask;
        }
    }
}
