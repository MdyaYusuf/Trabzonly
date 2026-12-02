import { useEffect, useMemo, useRef, useState } from 'react'
import { ListPagination } from '@/core/components/ListPagination'
import {
  clampRequestedListPage,
  getMaxListPage,
  shouldSkipListFetch,
} from '@/core/utils/listPagination'
import quizCategoryService from '@/features/quizzes/quizCategoryService'
import quizService from '@/features/quizzes/quizService'
import type { QuizCategoryResponseDto } from '@/features/quizzes/quizTypes'
import { AdminQuizDeleteModal } from '../components/AdminQuizDeleteModal'
import { AdminQuizListFilters } from '../components/AdminQuizListFilters'
import { AdminQuizListHeader } from '../components/AdminQuizListHeader'
import { AdminQuizTable } from '../components/AdminQuizTable'
import {
  buildAdminQuizCategoryFilterOptions,
  mapQuizAdminItemToListRow,
} from '../utils/adminQuizDraftUtils'
import type {
  AdminQuizListRow,
  AdminQuizSort,
  AdminQuizStatusFilter,
} from '../utils/adminQuizTypes'

const DEFAULT_PAGE_SIZE = 10

export function AdminQuizListPage() {
  const [search, setSearch] = useState('')
  const [debouncedSearch, setDebouncedSearch] = useState('')
  const [statusFilter, setStatusFilter] = useState<AdminQuizStatusFilter>('all')
  const [category, setCategory] = useState('all')
  const [sort, setSort] = useState<AdminQuizSort>('title-asc')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)
  const [rows, setRows] = useState<AdminQuizListRow[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [categories, setCategories] = useState<QuizCategoryResponseDto[]>([])
  const [isLoading, setIsLoading] = useState(true)
  const [deleteTarget, setDeleteTarget] = useState<AdminQuizListRow | null>(null)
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

  const listFiltersKey = `${debouncedSearch}|${statusFilter}|${category}|${sort}|${pageSize}`
  const prevListFiltersKeyRef = useRef(listFiltersKey)
  const suppressNextFetchRef = useRef(false)

  useEffect(() => {
    let cancelled = false

    async function loadCategories() {
      const result = await quizCategoryService.getAllForAdmin()

      if (cancelled) {
        return
      }

      if (result.success && result.data) {
        setCategories(result.data)
      } else {
        setCategories([])
      }
    }

    void loadCategories()

    return () => {
      cancelled = true
    }
  }, [])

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

    async function loadQuizzes() {
      setIsLoading(true)

      const isActive =
        statusFilter === 'all' ? undefined : statusFilter === 'active'

      const query = {
        pageSize,
        search: debouncedSearch || undefined,
        isActive,
        quizCategoryId: category === 'all' ? undefined : Number(category),
        sort,
      }

      let requestPage = page
      let result = await quizService.getAllForAdmin({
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
          result = await quizService.getAllForAdmin({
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
        setRows(result.data.items.map(mapQuizAdminItemToListRow))
        setTotalCount(result.data.totalCount)
      } else {
        setRows([])
        setTotalCount(0)
      }

      setIsLoading(false)
    }

    void loadQuizzes()

    return () => {
      cancelled = true
    }
  }, [page, pageSize, debouncedSearch, statusFilter, category, sort, listVersion, listFiltersKey])

  const categoryOptions = useMemo(
    () => buildAdminQuizCategoryFilterOptions(categories),
    [categories],
  )

  function clearFilters() {
    setSearch('')
    setDebouncedSearch('')
    setStatusFilter('all')
    setCategory('all')
    setSort('title-asc')
    setPage(1)
  }

  async function handleConfirmDelete() {
    if (!deleteTarget || deletingId != null) {
      return
    }

    const deletedId = deleteTarget.id
    setDeletingId(deletedId)

    const result = await quizService.remove(deletedId)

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
        <AdminQuizListHeader />

        <AdminQuizListFilters
          search={search}
          statusFilter={statusFilter}
          category={category}
          sort={sort}
          categoryOptions={categoryOptions}
          onSearchChange={setSearch}
          onStatusChange={setStatusFilter}
          onCategoryChange={setCategory}
          onSortChange={setSort}
          onClear={clearFilters}
        />

        {isLoading ? (
          <p className="font-body py-space-xl text-center text-body-md text-on-surface-variant">
            Quizler yükleniyor...
          </p>
        ) : (
          <AdminQuizTable
            rows={rows}
            deletingId={deletingId}
            onDelete={setDeleteTarget}
          />
        )}

        {!isLoading && totalCount > 0 ? (
          <ListPagination
            currentPage={currentPage}
            totalPages={totalPages}
            totalCount={totalCount}
            itemLabel="Quiz"
            onPageChange={setPage}
            pageSize={pageSize}
            onPageSizeChange={setPageSize}
          />
        ) : null}
      </main>

      <AdminQuizDeleteModal
        open={deleteTarget != null}
        quizTitle={deleteTarget?.title ?? 'Quiz'}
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
