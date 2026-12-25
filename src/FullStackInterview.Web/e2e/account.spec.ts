import { expect, test } from '@playwright/test'
import { emailedLink, finishSetup, password, signIn, signUp } from './helpers'

test('a new learner signs up, sets preferences, and finds them again after signing back in', async ({ page }) => {
  const email = await signUp(page)

  await page.getByRole('checkbox', { name: /C# \/ \.NET/ }).check()
  await page.getByRole('checkbox', { name: /TypeScript/ }).check()
  await page.getByRole('button', { name: 'Next' }).click()
  await page.getByRole('radio', { name: /Senior/ }).check()
  await page.getByRole('button', { name: 'Next' }).click()
  await page.getByRole('radio', { name: '3 hours' }).check()
  const date = new Date()
  date.setDate(date.getDate() + 10)
  const pad = (n: number) => String(n).padStart(2, '0')
  await page
    .getByLabel(/Interview date/)
    .fill(`${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`)
  await page.getByRole('button', { name: 'Finish setup' }).click()

  const expectDashboard = async () => {
    await expect(page.getByRole('heading', { name: '10 days until your interview' })).toBeVisible()
    await expect(page.getByText('Preparing for senior roles')).toBeVisible()
    await expect(page.getByText('Your goal is 3 hours.')).toBeVisible()
    const tracks = page.getByRole('region', { name: 'Your tracks' })
    await expect(tracks.getByRole('link')).toHaveText([/C# \/ \.NET/, /TypeScript/])
  }
  await expectDashboard()
  await page.reload()
  await expectDashboard()

  await page.goto('/more')
  await page.getByRole('button', { name: 'Sign out' }).click()
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
  await page.goto('/')
  await signIn(page, email)
  await expectDashboard()
})

test('signed-out visitors cannot reach private pages or data', async ({ page, request }) => {
  for (const path of ['/', '/study/questions', '/settings', '/admin/questions']) {
    await page.goto(path)
    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
  }
  for (const path of ['/api/profile', '/api/account/export', '/api/admin/summary']) {
    expect((await request.get(path)).status()).toBe(401)
  }
})

test('a learner is refused admin access', async ({ page }) => {
  await signUp(page)
  await finishSetup(page)
  await page.goto('/admin')
  await expect(page.getByRole('heading', { name: 'Page not found' })).toBeVisible()
  expect((await page.request.get('/api/admin/summary')).status()).toBe(403)
})

test('a forgotten password can be reset by email', async ({ page }) => {
  const email = await signUp(page)
  await page.context().clearCookies()
  await page.goto('/forgot-password')
  await page.getByLabel('Email').fill(email)
  await page.getByRole('button', { name: 'Send link' }).click()
  await expect(page.getByText(/a link to choose a new password/)).toBeVisible()

  await page.goto(await emailedLink(email, 'reset-password'))
  await page.getByLabel('New password').fill('a brand new password')
  await page.getByRole('button', { name: 'Save new password' }).click()
  await expect(page.getByText('Password changed. Sign in with your new password.')).toBeVisible()
  await signIn(page, email, password)
  await expect(page.getByRole('alert')).toContainText("don't match")
  await signIn(page, email, 'a brand new password')
  await expect(page.getByRole('heading', { name: 'What are you preparing for?' })).toBeVisible()
})

test('settings change preferences, export data and delete the account', async ({ page }) => {
  const email = await signUp(page)
  await finishSetup(page)
  await page.goto('/settings')
  await page.getByRole('checkbox', { name: /JavaScript/ }).check()
  await page.getByRole('button', { name: 'Save preferences' }).click()
  await expect(page.getByText('Preferences saved.')).toBeVisible()
  await page.reload()
  await expect(page.getByRole('checkbox', { name: /JavaScript/ })).toBeChecked()

  const download = page.waitForEvent('download')
  await page.getByRole('link', { name: 'Download your data' }).click()
  expect((await download).suggestedFilename()).toBe('fullstackinterview-data.json')

  await page.getByText('Delete your account').click()
  await page.getByLabel('Enter your password to confirm').fill('not my password')
  await page.getByRole('button', { name: 'Delete account' }).click()
  await expect(page.getByText("That password isn't right.")).toBeVisible()
  await page.getByLabel('Enter your password to confirm').fill(password)
  await page.getByRole('button', { name: 'Delete account' }).click()
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
  await signIn(page, email)
  await expect(page.getByRole('alert')).toContainText("don't match")
})

test('setup works with only a keyboard', async ({ page }) => {
  await signUp(page)
  await page.getByRole('checkbox', { name: /SQL/ }).focus()
  await page.keyboard.press('Space')
  await page.keyboard.press('Enter')
  await expect(page.getByRole('heading', { name: 'Which level?' })).toBeFocused()
  await page.keyboard.press('Tab')
  await page.keyboard.press('Space')
  await page.keyboard.press('ArrowDown')
  await page.keyboard.press('Enter')
  await expect(page.getByRole('heading', { name: 'When, and how much?' })).toBeFocused()
  await page.keyboard.press('Tab')
  await page.keyboard.press('Enter')
  await expect(page.getByText('Preparing for mid-level roles')).toBeVisible()
})
