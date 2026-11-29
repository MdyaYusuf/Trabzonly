import { useEffect, useRef, useState } from 'react'
import {
  clampRequestedListPage,
  shouldSkipListFetch,
} from '@/core/utils/listPagination'
import { SquadGalleryCard } from '@/features/squads/components/SquadGalleryCard'
import { SquadsGalleryPagination } from '@/features/squads/components/SquadsGalleryPagination'
import squadService from '@/features/squads/squadService'
import { mapSquadPreviewToGalleryCard } from '@/features/squads/utils/mapSquadToGalleryCard'
import {
  PAGE_SIZE,
  type SquadGalleryCardData,
} from '@/features/squads/utils/squadsGalleryTypes'

type PublicMemberProfileSquadsProps = {
  userId: string
}

export function PublicMemberProfileSquads({ userId }: PublicMemberProfileSquadsProps) {
  const [page, setPage] = useState(1)
  const [squads, setSquads] = useState<SquadGalleryCardData[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [isLoading, setIsLoading] = useState(true)

  const listFiltersKey = userId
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

    async function loadSquads() {
      setIsLoading(true)

      let requestPage = page
      let result = await squadService.getByUserId(userId, {
        pageNumber: requestPage,
        pageSize: PAGE_SIZE,
        sort: 'newest',
      })

      if (cancelled) {
        return
      }

      if (result.success && result.data) {
        const clampedPage = clampRequestedListPage({
          requestedPage: requestPage,
          totalCount: result.data.totalCount,
          pageSize: PAGE_SIZE,
          setPage,
          suppressNextFetchRef,
        })

        if (clampedPage !== requestPage) {
          requestPage = clampedPage
          result = await squadService.getByUserId(userId, {
            pageNumber: requestPage,
            pageSize: PAGE_SIZE,
            sort: 'newest',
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
        setSquads(result.data.items.map(mapSquadPreviewToGalleryCard))
        setTotalCount(result.data.totalCount)
        setTotalPages(Math.max(1, Math.ceil(result.data.totalCount / PAGE_SIZE)))
      } else {
        setSquads([])
        setTotalCount(0)
        setTotalPages(1)
      }

      setIsLoading(false)
    }

    void loadSquads()

    return () => {
      cancelled = true
    }
  }, [userId, page, listFiltersKey])

  const currentPage = Math.min(page, totalPages)

  if (isLoading) {
    return (
      <p className="font-body py-space-xl text-center text-body-md text-on-surface-variant">
        Kadrolar yükleniyor...
      </p>
    )
  }

  if (squads.length === 0) {
    return (
      <p className="font-body py-space-xl text-center text-body-md text-on-surface-variant">
        Bu üyenin henüz yayınlanmış kadrosu yok.
      </p>
    )
  }

  return (
    <div className="flex flex-col gap-space-md">
      <div className="grid grid-cols-1 gap-gutter md:grid-cols-2">
        {squads.map((squad) => (
          <SquadGalleryCard key={squad.id} squad={squad} />
        ))}
      </div>

      <SquadsGalleryPagination
        currentPage={currentPage}
        totalPages={totalPages}
        totalCount={totalCount}
        onPageChange={setPage}
      />
    </div>
  )
}
