import { useEffect, useRef, useState } from 'react'
import { ListPagination } from '@/core/components/ListPagination'
import {
  clampRequestedListPage,
  getMaxListPage,
  shouldSkipListFetch,
} from '@/core/utils/listPagination'
import playerService from '@/features/players/playerService'
import { PlayerCategory } from '@/features/players/playerTypes'
import { AdminPlayerDeleteModal } from '../components/AdminPlayerDeleteModal'
import { AdminPlayerListFilters } from '../components/AdminPlayerListFilters'
import { AdminPlayerListHeader } from '../components/AdminPlayerListHeader'
import { AdminPlayerTable } from '../components/AdminPlayerTable'
import { mapPlayerResponseToListRow } from '../utils/adminPlayerDraftUtils'
import {
  getAdminPlayerCreatePath,
  getAdminPlayerModule,
} from '../utils/adminPlayerModuleConfig'
import type {
  AdminPlayerListRow,
  AdminPlayerPositionFilter,
  AdminPlayerStatusFilter,
} from '../utils/adminPlayerTypes'

const DEFAULT_PAGE_SIZE = 10

type AdminPlayerListPageProps = {
  category?: PlayerCategory
}

export function AdminPlayerListPage({
  category = PlayerCategory.Current,
}: AdminPlayerListPageProps) {
  return <AdminPlayerListPageContent key={category} category={category} />
}

function AdminPlayerListPageContent({ category }: Required<AdminPlayerListPageProps>) {
  const module = getAdminPlayerModule(category)
  const [search, setSearch] = useState('')
  const [debouncedSearch, setDebouncedSearch] = useState('')
  const [statusFilter, setStatusFilter] = useState<AdminPlayerStatusFilter>('all')
  const [positionFilter, setPositionFilter] = useState<AdminPlayerPositionFilter>('all')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)
  const [rows, setRows] = useState<AdminPlayerListRow[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [isLoading, setIsLoading] = useState(true)
  const [deleteTarget, setDeleteTarget] = useState<AdminPlayerListRow | null>(null)
  const [deletingId, setDeletingId] = useState<number | null>(null)
  const [listVersion, setListVersion] = useState(0)

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setDebouncedSearch(search.trim())
    }, 300)

    return () => {
      window.clearTimeout(timer)
    }
  }, [search])

  const listFiltersKey = `${category}|${debouncedSearch}|${statusFilter}|${positionFilter}|${pageSize}`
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

    async function loadPlayers() {
      setIsLoading(true)

      const isActive =
        statusFilter === 'all' ? undefined : statusFilter === 'active'

      const query = {
        pageSize,
        search: debouncedSearch || undefined,
        positionGroup: positionFilter,
        category,
        isActive,
      }

      let requestPage = page
      let result = await playerService.getAllForAdmin({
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
          result = await playerService.getAllForAdmin({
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
        setRows(result.data.items.map(mapPlayerResponseToListRow))
        setTotalCount(result.data.totalCount)
      } else {
        setRows([])
        setTotalCount(0)
      }

      setIsLoading(false)
    }

    void loadPlayers()

    return () => {
      cancelled = true
    }
  }, [category, page, pageSize, debouncedSearch, statusFilter, positionFilter, listVersion, listFiltersKey])

  function clearFilters() {
    setSearch('')
    setDebouncedSearch('')
    setStatusFilter('all')
    setPositionFilter('all')
    setPage(1)
  }

  async function handleConfirmDelete() {
    if (!deleteTarget || deletingId != null) {
      return
    }

    const deletedId = deleteTarget.id
    setDeletingId(deletedId)

    const result = await playerService.remove(deletedId)

    if (result.success) {
      setDeleteTarget(null)
      setListVersion((prev) => prev + 1)
    }

    setDeletingId(null)
  }

  const totalPages = getMaxListPage(totalCount, pageSize)
  const currentPage = Math.min(page, totalPages)

  return (
    <div className="flex flex-col">
      <main className="mx-auto flex w-full max-w-[1360px] flex-col gap-space-lg px-4 py-space-lg sm:px-6 lg:px-12">
        <AdminPlayerListHeader
          title={module.listLabel}
          description={module.listDescription}
        />

        <AdminPlayerListFilters
          search={search}
          statusFilter={statusFilter}
          positionFilter={positionFilter}
          createPath={getAdminPlayerCreatePath(category)}
          addButtonLabel={module.addButtonLabel}
          onSearchChange={setSearch}
          onStatusChange={setStatusFilter}
          onPositionChange={setPositionFilter}
          onClear={clearFilters}
        />

        {isLoading ? (
          <p className="font-body py-space-xl text-center text-body-md text-on-surface-variant">
            {module.listLabel} yükleniyor...
          </p>
        ) : (
          <AdminPlayerTable
            players={rows}
            editPathPrefix={module.listPath}
            deletingId={deletingId}
            onDelete={setDeleteTarget}
            hideMarketColumn={module.hideMarketFields}
            hideAgeColumn={category === PlayerCategory.Legend}
          />
        )}

        {!isLoading && totalCount > 0 ? (
          <ListPagination
            currentPage={currentPage}
            totalPages={totalPages}
            totalCount={totalCount}
            itemLabel="Oyuncu"
            onPageChange={setPage}
            pageSize={pageSize}
            onPageSizeChange={setPageSize}
          />
        ) : null}
      </main>

      <AdminPlayerDeleteModal
        open={Boolean(deleteTarget)}
        playerName={deleteTarget?.fullName ?? 'Oyuncu'}
        isDeleting={deletingId != null}
        onCancel={() => {
          if (deletingId != null) {
            return
          }

          setDeleteTarget(null)
        }}
        onConfirm={() => {
          void handleConfirmDelete()
        }}
      />
    </div>
  )
}
