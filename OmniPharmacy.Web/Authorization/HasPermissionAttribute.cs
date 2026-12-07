using System;
using Microsoft.AspNetCore.Authorization;

namespace OmniPharmacy.Web.Authorization
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class HasPermissionAttribute : AuthorizeAttribute
    {
        public const string PolicyPrefix = "PERMISSION:";

        public string Permission { get; }

        public HasPermissionAttribute(string permission)
        {
            Permission = permission;
            Policy = $"{PolicyPrefix}{permission}";
        }
    }
}
