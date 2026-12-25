import AxeBuilder from '@axe-core/playwright'
import { expect, type Page } from '@playwright/test'
import { execFile } from 'node:child_process'
import { randomUUID } from 'node:crypto'
import { readdirSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import { promisify } from 'node:util'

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

const api = join(import.meta.dirname, '../../FullStackInterview.Api')

/** Administrator access can only come from the operator command, so this runs it. */
export async function signUpAdmin(page: Page) {
  const email = await signUp(page)
  await finishSetup(page)
  const dll = join(api, 'bin/Debug/net10.0/FullStackInterview.Api.dll')
  await promisify(execFile)('dotnet', [dll, 'grant-admin', email], {
    cwd: api,
    env: {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Development',
      ConnectionStrings__Default: `Data Source=${join(process.env.FSI_E2E_DIR ?? '', 'e2e.db')}`,
    },
  })
  await page.context().clearCookies()
  await page.goto('/login')
  await signIn(page, email)
  await expect(page.getByRole('heading', { name: 'Your interview prep' })).toBeVisible()
  return email
}

/** The example questions, with ids, titles and a tag that only this test uses. */
export function exampleQuestions() {
  const id = randomUUID().slice(0, 8)
  const file = JSON.parse(readFileSync(join(api, '../../content/schema/example.json'), 'utf8')) as {
    questions: { id: string; title: string; tags: string[] }[]
  }
  for (const question of file.questions) {
    question.id += `-${id}`
    question.title += ` ${id}`
    question.tags = [`tag-${id}`]
  }
  return { id, buffer: Buffer.from(JSON.stringify(file)) }
}
