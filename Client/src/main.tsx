/* eslint-disable react-refresh/only-export-components -- Route entry point owns lazy route declarations. */
import { lazy, StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import App from './App.tsx'
import { Provider } from 'react-redux'
import { store } from './core/store/store'
import { createBrowserRouter, RouterProvider } from 'react-router-dom'
import { ProtectedRoute } from './ProtectedRoute'
import { AdminLayout } from './layouts/AdminLayout'
import { PublicLayout } from './layouts/PublicLayout'
import { PlayerCategory } from '@/features/players/playerTypes'
import { HomePage } from './pages/HomePage'
import { ForbiddenPage } from '@/features/status/pages/ForbiddenPage'
import { NotFoundPage } from '@/features/status/pages/NotFoundPage'
import { ContentNotFoundPage } from '@/features/status/pages/ContentNotFoundPage'
import { ServerErrorPage } from '@/features/status/pages/ServerErrorPage'
import { StatusErrorBoundary } from '@/features/status/pages/StatusErrorBoundary'

const AdminHubPage = lazy(() =>
  import('@/features/admin/pages/AdminHubPage').then((m) => ({ default: m.AdminHubPage })),
)
const AdminPlayerListPage = lazy(() =>
  import('@/features/admin/pages/AdminPlayerListPage').then((m) => ({
    default: m.AdminPlayerListPage,
  })),
)
const AdminPlayerCreateEditPage = lazy(() =>
  import('@/features/admin/pages/AdminPlayerCreateEditPage').then((m) => ({
    default: m.AdminPlayerCreateEditPage,
  })),
)
const AdminCategoryListPage = lazy(() =>
  import('@/features/admin/pages/AdminCategoryListPage').then((m) => ({
    default: m.AdminCategoryListPage,
  })),
)
const AdminCategoryCreateEditPage = lazy(() =>
  import('@/features/admin/pages/AdminCategoryCreateEditPage').then((m) => ({
    default: m.AdminCategoryCreateEditPage,
  })),
)
const AdminPositionListPage = lazy(() =>
  import('@/features/admin/pages/AdminPositionListPage').then((m) => ({
    default: m.AdminPositionListPage,
  })),
)
const AdminPositionCreateEditPage = lazy(() =>
  import('@/features/admin/pages/AdminPositionCreateEditPage').then((m) => ({
    default: m.AdminPositionCreateEditPage,
  })),
)
const AdminSeasonListPage = lazy(() =>
  import('@/features/admin/pages/AdminSeasonListPage').then((m) => ({
    default: m.AdminSeasonListPage,
  })),
)
const AdminSeasonCreateEditPage = lazy(() =>
  import('@/features/admin/pages/AdminSeasonCreateEditPage').then((m) => ({
    default: m.AdminSeasonCreateEditPage,
  })),
)
const AdminStatisticListPage = lazy(() =>
  import('@/features/admin/pages/AdminStatisticListPage').then((m) => ({
    default: m.AdminStatisticListPage,
  })),
)
const AdminStatisticCreateEditPage = lazy(() =>
  import('@/features/admin/pages/AdminStatisticCreateEditPage').then((m) => ({
    default: m.AdminStatisticCreateEditPage,
  })),
)
const AdminInjuryListPage = lazy(() =>
  import('@/features/admin/pages/AdminInjuryListPage').then((m) => ({
    default: m.AdminInjuryListPage,
  })),
)
const AdminInjuryCreateEditPage = lazy(() =>
  import('@/features/admin/pages/AdminInjuryCreateEditPage').then((m) => ({
    default: m.AdminInjuryCreateEditPage,
  })),
)
const AdminQuizListPage = lazy(() =>
  import('@/features/admin/pages/AdminQuizListPage').then((m) => ({
    default: m.AdminQuizListPage,
  })),
)
const AdminQuizCreatePage = lazy(() =>
  import('@/features/admin/pages/AdminQuizCreatePage').then((m) => ({
    default: m.AdminQuizCreatePage,
  })),
)
const AdminQuizEditPage = lazy(() =>
  import('@/features/admin/pages/AdminQuizEditPage').then((m) => ({
    default: m.AdminQuizEditPage,
  })),
)
const AdminMemberListPage = lazy(() =>
  import('@/features/admin/pages/AdminMemberListPage').then((m) => ({
    default: m.AdminMemberListPage,
  })),
)
const AdminMemberDetailPage = lazy(() =>
  import('@/features/admin/pages/AdminMemberDetailPage').then((m) => ({
    default: m.AdminMemberDetailPage,
  })),
)
const AdminContactMessageListPage = lazy(() =>
  import('@/features/admin/pages/AdminContactMessageListPage').then((m) => ({
    default: m.AdminContactMessageListPage,
  })),
)
const AdminRoleListPage = lazy(() =>
  import('@/features/admin/pages/AdminRoleListPage').then((m) => ({
    default: m.AdminRoleListPage,
  })),
)
const AdminRoleCreateEditPage = lazy(() =>
  import('@/features/admin/pages/AdminRoleCreateEditPage').then((m) => ({
    default: m.AdminRoleCreateEditPage,
  })),
)
const AdminPollListPage = lazy(() =>
  import('@/features/admin/pages/AdminPollListPage').then((m) => ({
    default: m.AdminPollListPage,
  })),
)
const AdminPollCreateEditPage = lazy(() =>
  import('@/features/admin/pages/AdminPollCreateEditPage').then((m) => ({
    default: m.AdminPollCreateEditPage,
  })),
)
const AdminMatchWeekFixturesPage = lazy(() =>
  import('@/features/admin/pages/AdminMatchWeekFixturesPage').then((m) => ({
    default: m.AdminMatchWeekFixturesPage,
  })),
)
const AdminMatchWeekLineupPage = lazy(() =>
  import('@/features/admin/pages/AdminMatchWeekLineupPage').then((m) => ({
    default: m.AdminMatchWeekLineupPage,
  })),
)
const LoginPage = lazy(() =>
  import('@/features/auth/pages/LoginPage').then((m) => ({ default: m.LoginPage })),
)
const RegisterPage = lazy(() =>
  import('@/features/auth/pages/RegisterPage').then((m) => ({ default: m.RegisterPage })),
)
const VerifyEmailPage = lazy(() =>
  import('@/features/auth/pages/VerifyEmailPage').then((m) => ({ default: m.VerifyEmailPage })),
)
const ForgotPasswordPage = lazy(() =>
  import('@/features/auth/pages/ForgotPasswordPage').then((m) => ({
    default: m.ForgotPasswordPage,
  })),
)
const ResetPasswordPage = lazy(() =>
  import('@/features/auth/pages/ResetPasswordPage').then((m) => ({
    default: m.ResetPasswordPage,
  })),
)
const PlayerDirectoryPage = lazy(() =>
  import('@/features/players/pages/PlayerDirectoryPage').then((m) => ({
    default: m.PlayerDirectoryPage,
  })),
)
const PlayerDetailPage = lazy(() =>
  import('@/features/players/pages/PlayerDetailPage').then((m) => ({
    default: m.PlayerDetailPage,
  })),
)
const PostsFeedPage = lazy(() =>
  import('@/features/posts/pages/PostsFeedPage').then((m) => ({ default: m.PostsFeedPage })),
)
const PostDetailPage = lazy(() =>
  import('@/features/posts/pages/PostDetailPage').then((m) => ({ default: m.PostDetailPage })),
)
const PostCreateEditPage = lazy(() =>
  import('@/features/posts/pages/PostCreateEditPage').then((m) => ({
    default: m.PostCreateEditPage,
  })),
)
const ProfileSettingsPage = lazy(() =>
  import('@/features/users/pages/ProfileSettingsPage').then((m) => ({
    default: m.ProfileSettingsPage,
  })),
)
const PublicMemberProfilePage = lazy(() =>
  import('@/features/users/pages/PublicMemberProfilePage').then((m) => ({
    default: m.PublicMemberProfilePage,
  })),
)
const SquadsGalleryPage = lazy(() =>
  import('@/features/squads/pages/SquadsGalleryPage').then((m) => ({
    default: m.SquadsGalleryPage,
  })),
)
const SquadBuilderPage = lazy(() =>
  import('@/features/squads/pages/SquadBuilderPage').then((m) => ({
    default: m.SquadBuilderPage,
  })),
)
const SquadDetailPage = lazy(() =>
  import('@/features/squads/pages/SquadDetailPage').then((m) => ({
    default: m.SquadDetailPage,
  })),
)
const MySquadsPage = lazy(() =>
  import('@/features/squads/pages/MySquadsPage').then((m) => ({ default: m.MySquadsPage })),
)
const QuizListPage = lazy(() =>
  import('@/features/quizzes/pages/QuizListPage').then((m) => ({ default: m.QuizListPage })),
)
const TakeQuizPage = lazy(() =>
  import('@/features/quizzes/pages/TakeQuizPage').then((m) => ({ default: m.TakeQuizPage })),
)
const QuizResultPage = lazy(() =>
  import('@/features/quizzes/pages/QuizResultPage').then((m) => ({
    default: m.QuizResultPage,
  })),
)
const CommunityRulesPage = lazy(() =>
  import('@/features/community/pages/CommunityRulesPage').then((m) => ({
    default: m.CommunityRulesPage,
  })),
)
const MatchWeekPage = lazy(() =>
  import('@/features/matchWeek/pages/MatchWeekPage').then((m) => ({
    default: m.MatchWeekPage,
  })),
)

const router = createBrowserRouter([
  {
    path: '/',
    element: <App />,
    errorElement: <StatusErrorBoundary />,
    children: [
      {
        element: <PublicLayout />,
        children: [
          {
            index: true,
            element: <HomePage />,
          },
          {
            path: 'login',
            element: <LoginPage />,
          },
          {
            path: 'register',
            element: <RegisterPage />,
          },
          {
            path: 'sifremi-unuttum',
            element: <ForgotPasswordPage />,
          },
          {
            path: 'sifre-sifirla',
            element: <ResetPasswordPage />,
          },
          {
            path: 'eposta-dogrula',
            element: <VerifyEmailPage />,
          },
          {
            path: 'topluluk-kurallari',
            element: <CommunityRulesPage />,
          },
          {
            path: 'erisim-yok',
            element: <ForbiddenPage />,
          },
          {
            path: 'sayfa-bulunamadi',
            element: <NotFoundPage />,
          },
          {
            path: 'icerik-bulunamadi',
            element: <ContentNotFoundPage />,
          },
          {
            path: 'sunucu-hatasi',
            element: <ServerErrorPage />,
          },
          {
            path: 'oyuncular',
            element: <PlayerDirectoryPage />,
          },
          {
            path: 'oyuncular/:playerId',
            element: <PlayerDetailPage />,
          },
          {
            path: 'gonderiler',
            element: <PostsFeedPage />,
          },
          {
            path: 'gonderiler/yeni',
            element: <PostCreateEditPage mode="create" />,
          },
          {
            path: 'gonderiler/:postId/duzenle',
            element: <PostCreateEditPage mode="edit" />,
          },
          {
            path: 'gonderiler/:postId',
            element: <PostDetailPage />,
          },
          {
            path: 'profil',
            element: <ProfileSettingsPage />,
          },
          {
            path: 'uyeler/:username',
            element: <PublicMemberProfilePage />,
          },
          {
            path: 'kadrolar',
            element: <SquadsGalleryPage />,
          },
          {
            path: 'kadrolar/olustur',
            element: <SquadBuilderPage />,
          },
          {
            path: 'kadrolar/:squadId',
            element: <SquadDetailPage />,
          },
          {
            path: 'quizler',
            element: <QuizListPage />,
          },
          {
            path: 'quizler/:quizId/sonuc',
            element: <QuizResultPage />,
          },
          {
            path: 'quizler/:quizId',
            element: <TakeQuizPage />,
          },
          {
            path: 'mac-haftasi',
            element: <MatchWeekPage />,
          },
          {
            path: '*',
            element: <NotFoundPage />,
          },
        ],
      },
      {
        element: <ProtectedRoute />,
        children: [
          {
            element: <PublicLayout />,
            children: [
              {
                path: 'kadrolarim',
                element: <MySquadsPage />,
              },
              {
                path: 'kadrolar/:squadId/duzenle',
                element: <SquadBuilderPage />,
              },
            ],
          },
        ],
      },
      {
        element: <ProtectedRoute allowedRoles={['Admin']} />,
        children: [
          {
            element: <AdminLayout />,
            children: [
              {
                path: 'yonetim',
                element: <AdminHubPage />,
              },
              {
                path: 'yonetim/oyuncular',
                element: <AdminPlayerListPage />,
              },
              {
                path: 'yonetim/oyuncular/yeni',
                element: <AdminPlayerCreateEditPage mode="create" />,
              },
              {
                path: 'yonetim/oyuncular/:playerId/duzenle',
                element: <AdminPlayerCreateEditPage mode="edit" />,
              },
              {
                path: 'yonetim/efsaneler',
                element: <AdminPlayerListPage category={PlayerCategory.Legend} />,
              },
              {
                path: 'yonetim/efsaneler/yeni',
                element: (
                  <AdminPlayerCreateEditPage mode="create" category={PlayerCategory.Legend} />
                ),
              },
              {
                path: 'yonetim/efsaneler/:playerId/duzenle',
                element: (
                  <AdminPlayerCreateEditPage mode="edit" category={PlayerCategory.Legend} />
                ),
              },
              {
                path: 'yonetim/transfer-hedefleri',
                element: <AdminPlayerListPage category={PlayerCategory.TransferTarget} />,
              },
              {
                path: 'yonetim/transfer-hedefleri/yeni',
                element: (
                  <AdminPlayerCreateEditPage
                    mode="create"
                    category={PlayerCategory.TransferTarget}
                  />
                ),
              },
              {
                path: 'yonetim/transfer-hedefleri/:playerId/duzenle',
                element: (
                  <AdminPlayerCreateEditPage
                    mode="edit"
                    category={PlayerCategory.TransferTarget}
                  />
                ),
              },
              {
                path: 'yonetim/kategoriler',
                element: <AdminCategoryListPage />,
              },
              {
                path: 'yonetim/kategoriler/yeni',
                element: <AdminCategoryCreateEditPage mode="create" />,
              },
              {
                path: 'yonetim/kategoriler/:categoryId/duzenle',
                element: <AdminCategoryCreateEditPage mode="edit" />,
              },
              {
                path: 'yonetim/pozisyonlar',
                element: <AdminPositionListPage />,
              },
              {
                path: 'yonetim/pozisyonlar/yeni',
                element: <AdminPositionCreateEditPage mode="create" />,
              },
              {
                path: 'yonetim/pozisyonlar/:positionId/duzenle',
                element: <AdminPositionCreateEditPage mode="edit" />,
              },
              {
                path: 'yonetim/sezonlar',
                element: <AdminSeasonListPage />,
              },
              {
                path: 'yonetim/sezonlar/yeni',
                element: <AdminSeasonCreateEditPage mode="create" />,
              },
              {
                path: 'yonetim/sezonlar/:seasonId/duzenle',
                element: <AdminSeasonCreateEditPage mode="edit" />,
              },
              {
                path: 'yonetim/istatistikler',
                element: <AdminStatisticListPage />,
              },
              {
                path: 'yonetim/istatistikler/yeni',
                element: <AdminStatisticCreateEditPage mode="create" />,
              },
              {
                path: 'yonetim/istatistikler/:statisticId/duzenle',
                element: <AdminStatisticCreateEditPage mode="edit" />,
              },
              {
                path: 'yonetim/sakatliklar',
                element: <AdminInjuryListPage />,
              },
              {
                path: 'yonetim/sakatliklar/yeni',
                element: <AdminInjuryCreateEditPage mode="create" />,
              },
              {
                path: 'yonetim/sakatliklar/:injuryId/duzenle',
                element: <AdminInjuryCreateEditPage mode="edit" />,
              },
              {
                path: 'yonetim/quizler',
                element: <AdminQuizListPage />,
              },
              {
                path: 'yonetim/quizler/yeni',
                element: <AdminQuizCreatePage />,
              },
              {
                path: 'yonetim/quizler/:quizId/duzenle',
                element: <AdminQuizEditPage />,
              },
              {
                path: 'yonetim/anketler',
                element: <AdminPollListPage />,
              },
              {
                path: 'yonetim/anketler/yeni',
                element: <AdminPollCreateEditPage mode="create" />,
              },
              {
                path: 'yonetim/anketler/:pollId/duzenle',
                element: <AdminPollCreateEditPage mode="edit" />,
              },
              {
                path: 'yonetim/mac-haftasi/fikstur',
                element: <AdminMatchWeekFixturesPage />,
              },
              {
                path: 'yonetim/mac-haftasi/kadro',
                element: <AdminMatchWeekLineupPage />,
              },
              {
                path: 'yonetim/uyeler',
                element: <AdminMemberListPage />,
              },
              {
                path: 'yonetim/uyeler/:memberId',
                element: <AdminMemberDetailPage />,
              },
              {
                path: 'yonetim/mesajlar',
                element: <AdminContactMessageListPage />,
              },
              {
                path: 'yonetim/roller',
                element: <AdminRoleListPage />,
              },
              {
                path: 'yonetim/roller/yeni',
                element: <AdminRoleCreateEditPage mode="create" />,
              },
              {
                path: 'yonetim/roller/:roleId/duzenle',
                element: <AdminRoleCreateEditPage mode="edit" />,
              },
            ],
          },
        ],
      },
    ],
  },
])

const rootElement = document.getElementById('root')

if (!rootElement) {
  throw new Error('Root element bulunamadı.')
}

createRoot(rootElement).render(
  <StrictMode>
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>
  </StrictMode>,
)
