namespace Api.Core.Security;

public static class SecurityHeaders
{
  public static string BuildContentSecurityPolicy(bool isDevelopment)
  {
    string connectSrc = isDevelopment
      ? "connect-src 'self' https: http://localhost:5173 ws://localhost:5173;"
      : "connect-src 'self' https:;";

    return string.Join(
      " ",
      "default-src 'self';",
      "base-uri 'self';",
      "frame-ancestors 'none';",
      "object-src 'none';",
      "script-src 'self';",
      "style-src 'self' 'unsafe-inline';",
      "img-src 'self' data: blob: https:;",
      "font-src 'self' data:;",
      connectSrc,
      "form-action 'self';");
  }
}
