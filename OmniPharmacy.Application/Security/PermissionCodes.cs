using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniPharmacy.Application.Security
{
    /// <summary>
    /// Chuẩn hóa mã quyền: "medicine.update" / "MEDICINE:EDIT" đều quy về cùng một khóa dạng "MODULE:ACTION".
    /// Đồng thời ánh xạ các hành động chuyên biệt (UPDATE/EDIT, WAREHOUSE:IMPORT/CREATE, WAREHOUSE:ADJUST/EDIT, ORDER:CANCEL/DELETE).
    /// </summary>
    public static class PermissionCodes
    {
        /// <summary>Các phân hệ quản trị hệ thống cốt lõi: vai trò ADMIN luôn giữ các quyền này để quản lý hạ tầng.</summary>
        public static readonly string[] SystemModules = { "USER", "MENU", "RBAC", "SETTINGS", "AUDIT", "MEDIA", "BANNER", "THEME", "LAYOUT", "REVIEW", "AI_CHAT", "ARTICLE", "SYSTEM" };

        /// <summary>Các phân hệ nghiệp vụ bán thuốc & lâm sàng: vai trò PHARMACIST toàn quyền vận hành.</summary>
        public static readonly string[] PharmacyStoreModules = { "MEDICINE", "ORDER", "POS", "WAREHOUSE", "BATCH", "SUPPLIER", "REPORT", "CRM", "LOYALTY", "PROMOTION", "PRESCRIPTION", "DDI", "INTERNAL_MAIL", "NOTIFICATION", "AI_ADVISOR", "FINANCE" };

        public static bool IsSystemModule(string? moduleGroup)
        {
            if (string.IsNullOrWhiteSpace(moduleGroup)) return false;
            return SystemModules.Contains(moduleGroup.Trim().ToUpperInvariant());
        }

        public static string Normalize(string? code)
        {
            return (code ?? string.Empty).Trim().ToUpperInvariant().Replace('.', ':');
        }

        public static string Build(string? moduleGroup, string? action)
        {
            return $"{(moduleGroup ?? string.Empty).Trim().ToUpperInvariant()}:{(action ?? string.Empty).Trim().ToUpperInvariant()}";
        }

        /// <summary>
        /// Trả về toàn bộ khóa tương đương của một mã quyền (kể cả alias nghiệp vụ).
        /// </summary>
        public static IReadOnlyList<string> Expand(string? code)
        {
            var normalized = Normalize(code);
            var set = new HashSet<string>(StringComparer.Ordinal) { normalized };

            var parts = normalized.Split(':');
            if (parts.Length == 2)
            {
                var module = parts[0];
                var action = parts[1];

                // Alias chung UPDATE <-> EDIT, MANAGE -> EDIT/UPDATE
                if (action is "UPDATE" or "EDIT")
                {
                    set.Add($"{module}:EDIT");
                    set.Add($"{module}:UPDATE");
                }
                else if (action == "MANAGE")
                {
                    set.Add($"{module}:EDIT");
                    set.Add($"{module}:UPDATE");
                }

                // Alias nghiệp vụ Kho (WAREHOUSE)
                if (module == "WAREHOUSE")
                {
                    if (action is "IMPORT" or "CREATE")
                    {
                        set.Add("WAREHOUSE:IMPORT");
                        set.Add("WAREHOUSE:CREATE");
                    }
                    else if (action is "ADJUST" or "EDIT" or "UPDATE")
                    {
                        set.Add("WAREHOUSE:ADJUST");
                        set.Add("WAREHOUSE:EDIT");
                        set.Add("WAREHOUSE:UPDATE");
                    }
                }

                // Alias nghiệp vụ Đơn hàng (ORDER:CANCEL <-> ORDER:DELETE)
                if (module == "ORDER" && action is "CANCEL" or "DELETE")
                {
                    set.Add("ORDER:CANCEL");
                    set.Add("ORDER:DELETE");
                }

                // Alias nghiệp vụ POS: POS:VIEW <-> ORDER:CREATE
                if (module == "POS")
                {
                    set.Add("POS:VIEW");
                    set.Add("ORDER:CREATE");
                }

                // Alias Hệ thống & Cài đặt
                if (module == "SETTINGS")
                {
                    set.Add("SETTINGS:VIEW");
                    set.Add("SETTINGS:MANAGE");
                }
                if (module == "RBAC")
                {
                    set.Add("RBAC:VIEW");
                    set.Add("RBAC:MANAGE");
                }
                if (module == "SYSTEM")
                {
                    set.Add("SYSTEM:VIEW");
                    set.Add("SYSTEM:DASHBOARD");
                }
            }
            else if (parts.Length == 1 && !string.IsNullOrWhiteSpace(normalized))
            {
                // Cho phép truyền thẳng tên phân hệ như "ORDER", "MEDICINE", "MENU"
                set.Add($"{normalized}:VIEW");
                set.Add($"{normalized}:MANAGE");
                set.Add($"{normalized}:CREATE");
                set.Add($"{normalized}:UPDATE");
                set.Add($"{normalized}:DELETE");
            }

            return set.ToList();
        }

        /// <summary>
        /// Các khóa mà một bản ghi permission trong DB đại diện (theo Code và theo ModuleGroup:Action, gồm alias).
        /// </summary>
        public static IEnumerable<string> KeysOf(string? code, string? moduleGroup, string? action)
        {
            return Expand(code)
                .Concat(Expand(Build(moduleGroup, action)))
                .Distinct(StringComparer.Ordinal);
        }

        /// <summary>Kiểm tra một tập quyền hiệu lực có chứa mã quyền yêu cầu hay không.</summary>
        public static bool Contains(ISet<string> effective, string? requiredCode)
        {
            if (string.IsNullOrWhiteSpace(requiredCode)) return true;
            return Expand(requiredCode).Any(effective.Contains);
        }
    }
}
