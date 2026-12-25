import { expect, test, type Page, type TestInfo } from '@playwright/test'
import { expectSoundPage, finishSetup, signUp } from './helpers'

async function check(page: Page, info: TestInfo, name: string) {
  await expectSoundPage(page)
  if (process.env.FSI_SCREENSHOTS) {
    await page.screenshot({ path: `${process.env.FSI_SCREENSHOTS}/${info.project.name}-${name}.png` })
  }
}

test('public pages are accessible and fit the screen', async ({ page }, info) => {
  for (const path of ['login', 'register', 'forgot-password', 'reset-password', 'nowhere']) {
    await page.goto(`/${path}`)
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
    await check(page, info, path)
  }
  await page.goto('/confirm-email')
  await expect(page.getByRole('heading', { name: 'This link did not work' })).toBeVisible()
  await check(page, info, 'confirm-email')
})

test('setup is accessible and fits the screen', async ({ page }, info) => {
  await signUp(page)
  await page.getByRole('checkbox', { name: /SQL/ }).check()
  await check(page, info, 'welcome')
})

// Two shorter tests, so that they can run at the same time.
for (const paths of [
  ['', 'study', 'study/csharp-dotnet', 'study/questions', 'settings'],
  ['practice', 'coding', 'mock-interviews', 'progress', 'more'],
]) {
  test(`private pages are accessible and fit the screen: ${paths.join(' ')}`, async ({ page }, info) => {
    await signUp(page)
    await finishSetup(page)
    for (const path of paths) {
      await page.goto(`/${path}`)
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
      await check(page, info, path.replace('/', '-') || 'dashboard')
    }
  })
}

test('navigation reaches every section and marks the current one', async ({ page, isMobile }) => {
  await signUp(page)
  await finishSetup(page)
  const nav = page.getByRole('navigation', { name: 'Main' })
  await nav.getByRole('link', { name: 'Study' }).click()
  await expect(page.getByRole('heading', { name: 'Study', level: 1 })).toBeVisible()
  await expect(nav.getByRole('link', { name: 'Study' })).toHaveAttribute('aria-current', 'page')

  for (const name of ['Coding', 'Mock interviews', 'Settings']) {
    if (isMobile) {
      await nav.getByRole('link', { name: 'More' }).click()
      await page.getByRole('main').getByRole('link', { name }).click()
    } else {
      await nav.getByRole('link', { name }).click()
    }
    await expect(page.getByRole('heading', { name, level: 1 })).toBeVisible()
  }
})
