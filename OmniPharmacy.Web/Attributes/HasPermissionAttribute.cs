using System;
using OmniPharmacy.Web.Authorization;

namespace OmniPharmacy.Web.Attributes
{
    /// <summary>
    /// Attribute phân quyền tương thích ngược, kế thừa từ Dynamic Policy Authorization
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class HasPermissionAttribute : OmniPharmacy.Web.Authorization.HasPermissionAttribute
    {
        public HasPermissionAttribute(string permission) : base(permission)
        {
        }
    }
}
