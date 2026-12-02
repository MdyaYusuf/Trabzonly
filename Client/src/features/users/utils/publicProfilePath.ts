export function publicProfilePath(username: string): string {
  const cleaned = username.trim().replace(/^@+/, '')
  return `/uyeler/${encodeURIComponent(cleaned)}`
}
