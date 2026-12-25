import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import { open, saved, skills } from './test-app'

const learner = { email: 'a@example.com', isAdmin: false, onboarded: true }

test('visitors are sent to sign in, then back to the page they wanted', async () => {
  let user: object | null = null
  open('/study', null, {
    'GET /api/auth/session': () => ({ body: { user, csrfToken: 't' } }),
    'POST /api/auth/login': () => {
      user = learner
      return {}
    },
  })
  await userEvent.type(await screen.findByLabelText('Email'), 'a@example.com')
  await userEvent.type(screen.getByLabelText('Password'), 'long enough password')
  await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))
  expect(await screen.findByRole('heading', { name: 'Study' })).toBeInTheDocument()
})

test('setup asks for each required answer before saving', async () => {
  let onboarded = false
  const calls = open('/', null, {
    'GET /api/auth/session': () => ({ body: { user: { ...learner, onboarded }, csrfToken: 't' } }),
    'PUT /api/profile': () => {
      onboarded = true
      return { body: saved }
    },
  })
  const next = () => userEvent.click(screen.getByRole('button', { name: 'Next' }))

  await screen.findByRole('checkbox', { name: /SQL/ })
  await next()
  expect(screen.getByRole('alert')).toHaveTextContent('Choose at least one track.')
  await userEvent.click(screen.getByRole('checkbox', { name: /SQL/ }))
  await next()
  expect(screen.getByRole('heading', { name: 'Which level?' })).toHaveFocus()
  await next()
  expect(screen.getByRole('alert')).toHaveTextContent('Choose a level.')
  await userEvent.click(screen.getByRole('radio', { name: /Senior/ }))
  await next()
  await userEvent.click(screen.getByRole('button', { name: 'Finish setup' }))

  expect(await screen.findByRole('heading', { name: 'Your interview prep' })).toBeInTheDocument()
  expect(calls.find((call) => call.key === 'PUT /api/profile')?.body).toEqual(saved)
})

test('the dashboard says that nothing has been practiced', async () => {
  open('/', learner)
  expect(await screen.findByText(/No practice is recorded yet/)).toBeInTheDocument()
  expect(screen.queryByText(/%/)).not.toBeInTheDocument()
})

test('learners cannot open the admin page', async () => {
  const calls = open('/admin', learner)
  expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeInTheDocument()
  expect(calls.some((call) => call.key.includes('admin'))).toBe(false)
})

test('a failed load can be retried', async () => {
  let fail = true
  open('/study', learner, {
    'GET /api/skills': () => (fail ? { status: 403, body: { title: 'No' } } : { body: skills }),
  })
  const retry = await screen.findByRole('button', { name: 'Try again' })
  fail = false
  await userEvent.click(retry)
  expect(await screen.findByRole('link', { name: /JavaScript/ })).toBeInTheDocument()
})
