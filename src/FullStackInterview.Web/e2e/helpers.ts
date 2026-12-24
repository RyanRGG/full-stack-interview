import AxeBuilder from '@axe-core/playwright'
import { expect, type Page } from '@playwright/test'
import { randomUUID } from 'node:crypto'
import { readdirSync, readFileSync } from 'node:fs'
import { join } from 'node:path'

export const password = 'correct horse battery'
export const newEmail = () => `e2e-${randomUUID()}@example.com`

/** Waits for a development email and returns the link in it. */
export async function emailedLink(to: string, page: 'confirm-email' | 'reset-password') {
  const directory = join(process.env.FSI_E2E_DIR ?? '', 'mail')
  let link: string | undefined
  await expect
    .poll(() => {
      const files = readdirSync(directory, { withFileTypes: true }).filter((file) => file.name.endsWith('.txt'))
      const message = files
        .map((file) => readFileSync(join(directory, file.name), 'utf8'))
        .find((content) => content.startsWith(`To: ${to}\n`) && content.includes(`/${page}#`))
      link = message?.match(/^http\S+$/m)?.[0]
      return link
    })
    .toBeTruthy()
  return link as string
}

export async function signUp(page: Page) {
  const email = newEmail()
  await page.goto('/register')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Create account' }).click()
  await expect(page.getByRole('heading', { name: 'Check your email' })).toBeVisible()
  await page.goto(await emailedLink(email, 'confirm-email'))
  await page.getByRole('link', { name: 'Continue' }).click()
  await signIn(page, email)
  await expect(page.getByRole('heading', { name: 'What are you preparing for?' })).toBeVisible()
  return email
}

export async function signIn(page: Page, email: string, secret = password) {
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(secret)
  await page.getByRole('button', { name: 'Sign in' }).click()
}

export async function finishSetup(page: Page) {
  await page.getByRole('checkbox', { name: /SQL/ }).check()
  await page.getByRole('button', { name: 'Next' }).click()
  await page.getByRole('radio', { name: /Senior/ }).check()
  await page.getByRole('button', { name: 'Next' }).click()
  await page.getByRole('button', { name: 'Finish setup' }).click()
  await expect(page.getByRole('heading', { name: 'Your interview prep' })).toBeVisible()
}

/** Checks accessibility rules, and that nothing makes the page scroll sideways. */
export async function expectSoundPage(page: Page) {
  const { violations } = await new AxeBuilder({ page }).analyze()
  expect(violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`)).toEqual([])
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)
  expect(overflow, 'horizontal overflow').toBeLessThanOrEqual(0)
}
