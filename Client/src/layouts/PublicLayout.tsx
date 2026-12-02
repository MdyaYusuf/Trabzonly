import { Suspense } from 'react'
import { Outlet } from 'react-router-dom'
import { RouteFallback } from '@/core/components/RouteFallback'
import { SiteFooter } from '@/core/components/layout/SiteFooter'
import { SiteHeader } from '@/core/components/layout/SiteHeader'
export function PublicLayout() {
  return (
    <>
      <SiteHeader />
      <Suspense fallback={<RouteFallback />}>
        <Outlet />
      </Suspense>
      <SiteFooter />
    </>
  )
}
