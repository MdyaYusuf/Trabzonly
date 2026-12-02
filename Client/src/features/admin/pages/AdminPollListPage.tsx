import { useEffect, useRef, useState } from 'react'
import { ListPagination } from '@/core/components/ListPagination'
import {
  clampRequestedListPage,
  getMaxListPage,
  shouldSkipListFetch,
} from '@/core/utils/listPagination'
import pollService from '@/features/polls/pollService'
import { AdminPollDeactivateModal } from '../components/AdminPollDeactivateModal'
import { AdminPollListFilters } from '../components/AdminPollListFilters'
import { AdminPollListHeader } from '../components/AdminPollListHeader'
import { AdminPollTable } from '../components/AdminPollTable'
import { mapPollAdminItemToListRow } from '../utils/adminPollDraftUtils'
import type {
  AdminPollListRow,
  AdminPollScopeFilter,
  AdminPollSort,
  AdminPollStatusFilter,
} from '../utils/adminPollTypes'

const DEFAULT_PAGE_SIZE = 10

export function AdminPollListPage() {
  const [search, setSearch] = useState('')
  const [debouncedSearch, setDebouncedSearch] = useState('')
  const [statusFilter, setStatusFilter] = useState<AdminPollStatusFilter>('all')
  const [scopeFilter, setScopeFilter] = useState<AdminPollScopeFilter>('all')
  const [sort, setSort] = useState<AdminPollSort>('newest')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)
  const [rows, setRows] = useState<AdminPollListRow[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [isLoading, setIsLoading] = useState(true)
  const [deactivateTarget, setDeactivateTarget] = useState<AdminPollListRow | null>(null)
  const [deactivatingId, setDeactivatingId] = useState<number | null>(null)
  const [listVersion, setListVersion] = useState(0)

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setDebouncedSearch(search.trim())
    }, 300)

    return () => {
      window.clearTimeout(timer)
    }
  }, [search])

  const listFiltersKey = `${debouncedSearch}|${statusFilter}|${scopeFilter}|${sort}|${pageSize}`
  const prevListFiltersKeyRef = useRef(listFiltersKey)
  const suppressNextFetchRef = useRef(false)

  useEffect(() => {
    if (
      shouldSkipListFetch({
        prevFiltersKeyRef: prevListFiltersKeyRef,
        filtersKey: listFiltersKey,
        page,
        setPage,
        suppressNextFetchRef,
      })
    ) {
      return
    }

    let cancelled = false

    async function loadPolls() {
      setIsLoading(true)

      const isActive =
        statusFilter === 'all' ? undefined : statusFilter === 'active'

      const query = {
        pageSize,
        search: debouncedSearch || undefined,
        isActive,
        scope: scopeFilter === 'all' ? undefined : scopeFilter,
        sort,
      }

      let requestPage = page
      let result = await pollService.getAllForAdmin({
        ...query,
        pageNumber: requestPage,
      })

      if (cancelled) {
        return
      }

      if (result.success && result.data) {
        const clampedPage = clampRequestedListPage({
          requestedPage: requestPage,
          totalCount: result.data.totalCount,
          pageSize,
          setPage,
          suppressNextFetchRef,
        })

        if (clampedPage !== requestPage) {
          requestPage = clampedPage
          result = await pollService.getAllForAdmin({
            ...query,
            pageNumber: requestPage,
          })

          if (cancelled) {
            return
          }
        }
      }

      if (cancelled) {
        return
      }

      if (result.success && result.data) {
        setRows(result.data.items.map(mapPollAdminItemToListRow))
        setTotalCount(result.data.totalCount)
      } else {
        setRows([])
        setTotalCount(0)
      }

      setIsLoading(false)
    }

    void loadPolls()

    return () => {
      cancelled = true
    }
  }, [debouncedSearch, statusFilter, scopeFilter, sort, page, pageSize, listVersion, listFiltersKey])

  function clearFilters() {
    setSearch('')
    setDebouncedSearch('')
    setStatusFilter('all')
    setScopeFilter('all')
    setSort('newest')
    setPage(1)
  }

  async function handleConfirmDeactivate() {
    if (!deactivateTarget || deactivatingId != null) {
      return
    }

    const id = deactivateTarget.id
    setDeactivatingId(id)

    const result = await pollService.deactivate(id)

    if (result.success) {
      setDeactivateTarget(null)
      setListVersion((prev) => prev + 1)
    }

    setDeactivatingId(null)
  }

  const totalPages = getMaxListPage(totalCount, pageSize)
  const currentPage = Math.min(page, totalPages)

  return (
    <div className="flex flex-col">
      <main className="mx-auto flex w-full max-w-[1360px] flex-col gap-space-lg px-4 py-space-lg sm:px-6 lg:px-12">
        <AdminPollListHeader />

        <AdminPollListFilters
          search={search}
          statusFilter={statusFilter}
          scopeFilter={scopeFilter}
          sort={sort}
          onSearchChange={setSearch}
          onStatusChange={setStatusFilter}
          onScopeChange={setScopeFilter}
          onSortChange={setSort}
          onClear={clearFilters}
        />

        {isLoading ? (
          <p className="font-body py-space-xl text-center text-body-md text-on-surface-variant">
            Anketler yükleniyor...
          </p>
        ) : (
          <AdminPollTable
            polls={rows}
            deactivatingId={deactivatingId}
            onDeactivate={setDeactivateTarget}
          />
        )}

        {!isLoading && totalCount > 0 ? (
          <ListPagination
            currentPage={currentPage}
            totalPages={totalPages}
            totalCount={totalCount}
            itemLabel="Anket"
            onPageChange={setPage}
            pageSize={pageSize}
            onPageSizeChange={setPageSize}
          />
        ) : null}
      </main>

      <AdminPollDeactivateModal
        open={deactivateTarget != null}
        question={deactivateTarget?.question ?? ''}
        isDeactivating={deactivatingId != null}
        onCancel={() => {
          if (deactivatingId != null) {
            return
          }

          setDeactivateTarget(null)
        }}
        onConfirm={() => {
          void handleConfirmDeactivate()
        }}
      />
    </div>
  )
}
