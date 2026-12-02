import { Suspense, useCallback, useEffect, useState } from 'react'
import { Outlet, useLocation } from 'react-router-dom'
import { RouteFallback } from '@/core/components/RouteFallback'
import { AdminNavPanel } from '@/features/admin/components/AdminNavPanel'
import { AdminSidebar } from '@/features/admin/components/AdminSidebar'
import { AdminTopBar } from '@/features/admin/components/AdminTopBar'

export function AdminLayout() {
  const location = useLocation()
  const [mobileNavOpenPath, setMobileNavOpenPath] = useState<string | null>(null)
  const mobileNavOpen = mobileNavOpenPath === location.pathname

  const closeMobileNav = useCallback(() => {
    setMobileNavOpenPath(null)
  }, [])

  useEffect(() => {
    if (!mobileNavOpen) {
      return
    }

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        closeMobileNav()
      }
    }

    document.addEventListener('keydown', handleKeyDown)
    const previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'

    return () => {
      document.removeEventListener('keydown', handleKeyDown)
      document.body.style.overflow = previousOverflow
    }
  }, [mobileNavOpen, closeMobileNav])

  return (
    <div className="flex min-h-screen bg-background text-on-surface">
      <div className="hidden lg:flex">
        <AdminSidebar />
      </div>

      {mobileNavOpen ? (
        <div className="fixed inset-0 z-50 lg:hidden">
          <button
            type="button"
            aria-label="Menüyü kapat"
            className="absolute inset-0 cursor-pointer bg-black/45"
            onClick={closeMobileNav}
          />
          <div className="relative flex h-full w-64 max-w-[85vw] shadow-2xl">
            <AdminNavPanel
              className="min-h-full"
              onNavigate={closeMobileNav}
            />
            <button
              type="button"
              aria-label="Menüyü kapat"
              className="absolute top-space-sm right-space-sm flex h-9 w-9 cursor-pointer items-center justify-center bg-white/10 text-on-primary transition-colors hover:bg-white/20"
              onClick={closeMobileNav}
            >
              <span className="material-symbols-outlined text-[22px]">close</span>
            </button>
          </div>
        </div>
      ) : null}

      <div className="flex min-w-0 flex-1 flex-col">
        <AdminTopBar
          onMenuClick={() => {
            setMobileNavOpenPath(location.pathname)
          }}
        />

        <div className="flex-1 overflow-y-auto">
          <Suspense fallback={<RouteFallback />}>
            <Outlet />
          </Suspense>
        </div>
      </div>
    </div>
  )
}
