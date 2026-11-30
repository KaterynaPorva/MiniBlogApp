using System.Security.Cryptography;
using System.Text;

namespace MiniBlogApp.Mcp
{
    /** @brief Перевірка Bearer-токена для MCP-ендпоінта (порівняння за сталий час). */
    public static class McpAuth
    {
        public static bool IsAuthorized(string? authorizationHeader, string expectedToken)
        {
            const string prefix = "Bearer ";
            if (string.IsNullOrEmpty(authorizationHeader) || !authorizationHeader.StartsWith(prefix))
            {
                return false;
            }

            var provided = Encoding.UTF8.GetBytes(authorizationHeader[prefix.Length..].Trim());
            var expected = Encoding.UTF8.GetBytes(expectedToken);
            return CryptographicOperations.FixedTimeEquals(provided, expected);
        }
    }
}
