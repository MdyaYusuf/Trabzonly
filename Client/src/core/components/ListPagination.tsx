const DEFAULT_PAGE_SIZE_OPTIONS = [10, 20, 30] as const

type ListPaginationProps = {
  currentPage: number
  totalPages: number
  totalCount: number
  itemLabel: string
  onPageChange: (page: number) => void
  pageSize?: number
  pageSizeOptions?: readonly number[]
  onPageSizeChange?: (size: number) => void
}

function buildPageItems(currentPage: number, totalPages: number): (number | 'ellipsis')[] {
  if (totalPages <= 5) {
    return Array.from({ length: totalPages }, (_, index) => index + 1)
  }

  const items: (number | 'ellipsis')[] = [1]

  if (currentPage > 3) {
    items.push('ellipsis')
  }

  const start = Math.max(2, currentPage - 1)
  const end = Math.min(totalPages - 1, currentPage + 1)

  for (let page = start; page <= end; page += 1) {
    items.push(page)
  }

  if (currentPage < totalPages - 2) {
    items.push('ellipsis')
  }

  items.push(totalPages)

  return items
}

export function ListPagination({
  currentPage,
  totalPages,
  totalCount,
  itemLabel,
  onPageChange,
  pageSize,
  pageSizeOptions = DEFAULT_PAGE_SIZE_OPTIONS,
  onPageSizeChange,
}: ListPaginationProps) {
  const pageItems = buildPageItems(currentPage, totalPages)
  const navButtonClassName =
    'font-label flex items-center gap-1 bg-surface-container-low px-3 py-1.5 text-label-md text-on-surface transition-colors hover:bg-surface-container disabled:cursor-not-allowed disabled:opacity-50'

  return (
    <div className="mt-space-xl flex flex-col items-center justify-between gap-space-md border-t border-outline-variant/40 pt-space-lg sm:flex-row">
      <div className="flex flex-wrap items-center gap-space-sm">
        <span className="font-body text-body-sm text-on-surface-variant">
          Sayfa <strong>{currentPage}</strong> / {totalPages} (Toplam{' '}
          {totalCount.toLocaleString('tr-TR')} {itemLabel})
        </span>

        {pageSize !== undefined && onPageSizeChange ? (
          <label className="font-label flex items-center gap-space-xs text-label-md text-on-surface-variant">
            <span className="font-kicker text-kicker uppercase">Sayfa Başına:</span>
            <select
              value={pageSize}
              onChange={(event) => {
                const nextSize = pageSizeOptions.find(
                  (option) => String(option) === event.target.value,
                )

                if (nextSize === undefined) {
                  return
                }

                onPageSizeChange(nextSize)
              }}
              className="cursor-pointer border border-outline-variant/50 bg-surface px-space-sm py-1 outline-none focus:border-primary"
            >
              {pageSizeOptions.map((option) => (
                <option key={option} value={option}>
                  {option}
                </option>
              ))}
            </select>
          </label>
        ) : null}
      </div>

      <div className="flex items-center gap-1">
        <button
          type="button"
          disabled={currentPage <= 1}
          onClick={() => onPageChange(Math.max(1, currentPage - 1))}
          className={navButtonClassName}
        >
          <span className="material-symbols-outlined text-[16px]">chevron_left</span>
          Önceki
        </button>

        {pageItems.map((item, index) => {
          if (item === 'ellipsis') {
            return (
              <span key={`ellipsis-${index}`} className="font-label px-1 text-label-md text-outline">
                ...
              </span>
            )
          }

          const isActive = item === currentPage

          return (
            <button
              key={item}
              type="button"
              aria-current={isActive ? 'page' : undefined}
              onClick={() => onPageChange(item)}
              className={
                isActive
                  ? 'font-label h-8 w-8 bg-primary-container text-label-md font-bold text-on-primary'
                  : 'font-label h-8 w-8 bg-surface-container-low text-label-md text-on-surface transition-colors hover:bg-surface-container'
              }
            >
              {item}
            </button>
          )
        })}

        <button
          type="button"
          disabled={currentPage >= totalPages}
          onClick={() => onPageChange(Math.min(totalPages, currentPage + 1))}
          className={navButtonClassName}
        >
          Sonraki
          <span className="material-symbols-outlined text-[16px]">chevron_right</span>
        </button>
      </div>
    </div>
  )
}
