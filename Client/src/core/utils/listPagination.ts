/**
 * When list filters change while page > 1, schedule a reset to page 1 and
 * signal the caller to skip fetching on this effect run (the page change
 * re-triggers the effect once).
 *
 * Also consumes a one-shot suppress flag used after an in-effect page clamp
 * so the follow-up render does not repeat the same request.
 */
export function shouldSkipListFetch(options: {
  prevFiltersKeyRef: { current: string }
  filtersKey: string
  page: number
  setPage: (page: number) => void
  suppressNextFetchRef: { current: boolean }
}): boolean {
  const {
    prevFiltersKeyRef,
    filtersKey,
    page,
    setPage,
    suppressNextFetchRef,
  } = options

  if (suppressNextFetchRef.current) {
    suppressNextFetchRef.current = false
    return true
  }

  if (prevFiltersKeyRef.current === filtersKey) {
    return false
  }

  prevFiltersKeyRef.current = filtersKey

  if (page !== 1) {
    setPage(1)
    return true
  }

  return false
}

export function getMaxListPage(totalCount: number, pageSize: number): number {
  return Math.max(1, Math.ceil(totalCount / Math.max(1, pageSize)))
}

/** If requested page is past the end, clamp page state and return the page to load. */
export function clampRequestedListPage(options: {
  requestedPage: number
  totalCount: number
  pageSize: number
  setPage: (page: number) => void
  suppressNextFetchRef: { current: boolean }
}): number {
  const maxPage = getMaxListPage(options.totalCount, options.pageSize)

  if (options.requestedPage <= maxPage) {
    return options.requestedPage
  }

  options.suppressNextFetchRef.current = true
  options.setPage(maxPage)
  return maxPage
}
