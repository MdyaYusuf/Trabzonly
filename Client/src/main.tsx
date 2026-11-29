import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import App from './App.tsx'
import { Provider } from 'react-redux'
import { store } from './core/store/store'
import { createBrowserRouter, RouterProvider } from 'react-router-dom'
import { ProtectedRoute } from './ProtectedRoute'
import { AdminLayout } from './layouts/AdminLayout'
import { PublicLayout } from './layouts/PublicLayout'
import { AdminHubPage } from '@/features/admin/pages/AdminHubPage'
import { AdminPlayerListPage } from '@/features/admin/pages/AdminPlayerListPage'
import { AdminPlayerCreateEditPage } from '@/features/admin/pages/AdminPlayerCreateEditPage'
import { PlayerCategory } from '@/features/players/playerTypes'
import { AdminCategoryListPage } from '@/features/admin/pages/AdminCategoryListPage'
import { AdminCategoryCreateEditPage } from '@/features/admin/pages/AdminCategoryCreateEditPage'
import { AdminPositionListPage } from '@/features/admin/pages/AdminPositionListPage'
import { AdminPositionCreateEditPage } from '@/features/admin/pages/AdminPositionCreateEditPage'
import { AdminSeasonListPage } from '@/features/admin/pages/AdminSeasonListPage'
import { AdminSeasonCreateEditPage } from '@/features/admin/pages/AdminSeasonCreateEditPage'
import { AdminStatisticListPage } from '@/features/admin/pages/AdminStatisticListPage'
import { AdminStatisticCreateEditPage } from '@/features/admin/pages/AdminStatisticCreateEditPage'
import { AdminInjuryListPage } from '@/features/admin/pages/AdminInjuryListPage'
import { AdminInjuryCreateEditPage } from '@/features/admin/pages/AdminInjuryCreateEditPage'
import { AdminQuizListPage } from '@/features/admin/pages/AdminQuizListPage'
import { AdminQuizCreatePage } from '@/features/admin/pages/AdminQuizCreatePage'
import { AdminQuizEditPage } from '@/features/admin/pages/AdminQuizEditPage'
import { AdminMemberListPage } from '@/features/admin/pages/AdminMemberListPage'
import { AdminMemberDetailPage } from '@/features/admin/pages/AdminMemberDetailPage'
import { AdminContactMessageListPage } from '@/features/admin/pages/AdminContactMessageListPage'
import { AdminRoleListPage } from '@/features/admin/pages/AdminRoleListPage'
import { AdminRoleCreateEditPage } from '@/features/admin/pages/AdminRoleCreateEditPage'
import { AdminPollListPage } from '@/features/admin/pages/AdminPollListPage'
import { AdminPollCreateEditPage } from '@/features/admin/pages/AdminPollCreateEditPage'
import { AdminMatchWeekFixturesPage } from '@/features/admin/pages/AdminMatchWeekFixturesPage'
import { AdminMatchWeekLineupPage } from '@/features/admin/pages/AdminMatchWeekLineupPage'
import { HomePage } from './pages/HomePage'
import { LoginPage } from '@/features/auth/pages/LoginPage'
import { RegisterPage } from '@/features/auth/pages/RegisterPage'
import { VerifyEmailPage } from '@/features/auth/pages/VerifyEmailPage'
import { ForgotPasswordPage } from '@/features/auth/pages/ForgotPasswordPage'
import { ResetPasswordPage } from '@/features/auth/pages/ResetPasswordPage'
import { PlayerDirectoryPage } from '@/features/players/pages/PlayerDirectoryPage'
import { PlayerDetailPage } from '@/features/players/pages/PlayerDetailPage'
import { PostsFeedPage } from '@/features/posts/pages/PostsFeedPage'
import { PostDetailPage } from '@/features/posts/pages/PostDetailPage'
import { PostCreateEditPage } from '@/features/posts/pages/PostCreateEditPage'
import { ProfileSettingsPage } from '@/features/users/pages/ProfileSettingsPage'
import { PublicMemberProfilePage } from '@/features/users/pages/PublicMemberProfilePage'
import { SquadsGalleryPage } from '@/features/squads/pages/SquadsGalleryPage'
import { SquadBuilderPage } from '@/features/squads/pages/SquadBuilderPage'
import { SquadDetailPage } from '@/features/squads/pages/SquadDetailPage'
import { MySquadsPage } from '@/features/squads/pages/MySquadsPage'
import { QuizListPage } from '@/features/quizzes/pages/QuizListPage'
import { TakeQuizPage } from '@/features/quizzes/pages/TakeQuizPage'
import { QuizResultPage } from '@/features/quizzes/pages/QuizResultPage'
import { CommunityRulesPage } from '@/features/community/pages/CommunityRulesPage'
import { MatchWeekPage } from '@/features/matchWeek/pages/MatchWeekPage'
import { ForbiddenPage } from '@/features/status/pages/ForbiddenPage'
import { NotFoundPage } from '@/features/status/pages/NotFoundPage'
import { ContentNotFoundPage } from '@/features/status/pages/ContentNotFoundPage'
import { ServerErrorPage } from '@/features/status/pages/ServerErrorPage'
import { StatusErrorBoundary } from '@/features/status/pages/StatusErrorBoundary'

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
