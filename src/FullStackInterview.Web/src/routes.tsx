import type { RouteObject } from 'react-router'
import { AppShell } from './components/AppShell'
import { AdminOnly, OnboardedOnly, SignedInOnly, SignedOutOnly } from './components/guards'
import { AdminPage } from './pages/AdminPage'
import { EditQuestionPage, NewQuestionPage } from './pages/admin/EditorPage'
import { ImportPage } from './pages/admin/ImportPage'
import { AdminQuestionsPage } from './pages/admin/AdminQuestionsPage'
import { ReviewPage } from './pages/admin/ReviewPage'
import { CheckEmailPage, ConfirmEmailPage, ForgotPasswordPage, LoginPage, RegisterPage, ResetPasswordPage } from './pages/auth'
import { ComingLaterPage } from './pages/ComingLaterPage'
import { DashboardPage } from './pages/DashboardPage'
import { CrashPage, NotFoundPage } from './pages/errors'
import { MorePage } from './pages/MorePage'
import { OnboardingPage } from './pages/OnboardingPage'
import { QuestionPage } from './pages/QuestionPage'
import { QuestionsPage } from './pages/QuestionsPage'
import { SettingsPage } from './pages/SettingsPage'
import { StudyPage, TrackPage } from './pages/study'

export const routes: RouteObject[] = [
  {
    errorElement: <CrashPage />,
    children: [
      {
        element: <SignedOutOnly />,
        children: [
          { path: '/login', element: <LoginPage /> },
          { path: '/register', element: <RegisterPage /> },
          { path: '/check-email', element: <CheckEmailPage /> },
          { path: '/forgot-password', element: <ForgotPasswordPage /> },
        ],
      },
      { path: '/confirm-email', element: <ConfirmEmailPage /> },
      { path: '/reset-password', element: <ResetPasswordPage /> },
      {
        element: <SignedInOnly />,
        children: [
          { path: '/welcome', element: <OnboardingPage /> },
          {
            element: <OnboardedOnly />,
            children: [
              {
                element: <AppShell />,
                children: [
                  { index: true, element: <DashboardPage /> },
                  { path: '/study', element: <StudyPage /> },
                  { path: '/study/questions', element: <QuestionsPage /> },
                  { path: '/study/questions/:key', element: <QuestionPage /> },
                  { path: '/study/:slug', element: <TrackPage /> },
                  { path: '/practice', element: <ComingLaterPage feature="practice" /> },
                  { path: '/coding', element: <ComingLaterPage feature="coding" /> },
                  { path: '/mock-interviews', element: <ComingLaterPage feature="mock" /> },
                  { path: '/progress', element: <ComingLaterPage feature="progress" /> },
                  { path: '/more', element: <MorePage /> },
                  { path: '/settings', element: <SettingsPage /> },
                  {
                    element: <AdminOnly />,
                    children: [
                      { path: '/admin', element: <AdminPage /> },
                      { path: '/admin/questions', element: <AdminQuestionsPage /> },
                      { path: '/admin/import', element: <ImportPage /> },
                      { path: '/admin/questions/new', element: <NewQuestionPage /> },
                      { path: '/admin/questions/:key', element: <ReviewPage /> },
                      { path: '/admin/questions/:key/edit', element: <EditQuestionPage /> },
                    ],
                  },
                ],
              },
            ],
          },
        ],
      },
      {
        path: '*',
        element: (
          <main>
            <NotFoundPage />
          </main>
        ),
      },
    ],
  },
]
