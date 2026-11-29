const DATA_IMAGE_PREFIX = 'data:image/'

export function toSafeImageUrl(value: string | null | undefined): string | null {
  if (!value) {
    return null
  }

  const trimmed = value.trim()

  if (!trimmed) {
    return null
  }

  if (trimmed.startsWith('/')) {
    return trimmed
  }

  if (trimmed.startsWith('blob:')) {
    return trimmed
  }

  if (trimmed.startsWith(DATA_IMAGE_PREFIX)) {
    return trimmed
  }

  try {
    const url = new URL(trimmed, window.location.origin)

    if (url.protocol === 'http:' || url.protocol === 'https:') {
      return url.toString()
    }
  } catch {
    return null
  }

  return null
}
