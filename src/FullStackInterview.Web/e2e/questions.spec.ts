import { expect, test, type Page, type TestInfo } from '@playwright/test'
import { exampleQuestions, expectSoundPage, finishSetup, signUp, signUpAdmin } from './helpers'

async function check(page: Page, info: TestInfo, name: string) {
  await expectSoundPage(page)
  if (process.env.FSI_SCREENSHOTS) {
    await page.screenshot({ path: `${process.env.FSI_SCREENSHOTS}/${info.project.name}-${name}.png`, fullPage: true })
  }
}

async function confirmAndPublish(page: Page) {
  const boxes = page.getByRole('group', { name: 'Confirm before publishing' }).getByRole('checkbox')
  await expect(boxes).toHaveCount(5)
  for (const box of await boxes.all()) await box.check()
  await page.getByRole('button', { name: 'Publish to learners' }).click()
}

test('a question goes from an import, through review, to a learner', async ({ page, browser }, info) => {
  test.setTimeout(90_000)
  const { id, buffer } = exampleQuestions()
  await signUpAdmin(page)
  await page.goto('/admin')
  await check(page, info, 'admin')

  await page.getByRole('link', { name: 'Import questions' }).click()
  await page.getByLabel('Question file (JSON)').setInputFiles({ name: 'questions.json', mimeType: 'application/json', buffer })
  await page.getByRole('button', { name: 'Check file' }).click()
  await expect(page.getByRole('heading', { name: 'The file is valid' })).toBeVisible()
  await check(page, info, 'admin-import')
  await page.getByRole('button', { name: 'Import as drafts' }).click()
  await expect(page.getByRole('heading', { name: 'Import finished' })).toBeVisible()

  await page.goto(`/admin/questions?q=tag-${id}`)
  await expect(page.getByRole('heading', { name: '4 questions' })).toBeVisible()
  await check(page, info, 'admin-questions')

  // A learner sees nothing until a person has confirmed every check.
  const other = await browser.newContext(info.project.use)
  const learner = await other.newPage()
  await signUp(learner)
  await finishSetup(learner)
  const search = `/study/questions?q=tag-${id}`
  await learner.goto(search)
  await expect(learner.getByRole('heading', { name: '0 questions' })).toBeVisible()

  for (const title of ['primitive types', 'a blocking call']) {
    await page.goto(`/admin/questions?q=tag-${id}`)
    await page.getByRole('link', { name: title }).click()
    await page.getByRole('button', { name: 'Send for review' }).click()
    await expect(page.getByRole('button', { name: 'Publish to learners' })).toBeVisible()
    await check(page, info, `admin-review-${title.replaceAll(' ', '-')}`)
    await confirmAndPublish(page)
    await expect(page.getByText('Learners can see this version.')).toBeVisible()
  }

  await learner.reload()
  await expect(learner.getByRole('heading', { name: '2 questions' })).toBeVisible()
  await learner.getByText('Filters', { exact: true }).click()
  await check(learner, info, 'questions')
  await learner.getByLabel('Track').selectOption('TypeScript')
  await expect(learner.getByRole('heading', { name: '1 question' })).toBeVisible()
  await learner.getByRole('link', { name: 'primitive types' }).click()

  await expect(learner.getByRole('heading', { name: /primitive types/ })).toBeVisible()
  await check(learner, info, 'question')
  expect(await learner.content()).not.toContain('SECRET')
  await learner.getByRole('button', { name: 'Bookmark' }).click()
  await expect(learner.getByRole('button', { name: 'Bookmarked' })).toHaveAttribute('aria-pressed', 'true')
  await learner.getByRole('checkbox', { name: 'string' }).check()
  await learner.getByRole('checkbox', { name: 'Date' }).check()
  await learner.getByRole('button', { name: 'Show answer' }).click()
  await expect(learner.getByRole('heading', { name: 'Not quite' })).toBeFocused()
  await expect(learner.getByText('Correct, not chosen')).toBeVisible()
  await check(learner, info, 'question-answer')

  // Going back keeps the filters; the bookmark survives a reload.
  await learner.getByRole('link', { name: 'Back to questions' }).click()
  await expect(learner.getByRole('heading', { name: '1 question' })).toBeVisible()
  await learner.goto('/study/questions?bookmarked=true')
  await expect(learner.getByRole('link', { name: /primitive types/ })).toBeVisible()

  await learner.goto(search)
  await learner.getByRole('link', { name: 'a blocking call' }).click()
  await learner.getByRole('button', { name: 'Show answer' }).click()
  await expect(learner.getByRole('heading', { name: 'A strong answer' })).toBeVisible()
  await check(learner, info, 'question-written')
  await other.close()
})

test('an administrator writes a question and then revises the published version', async ({ page }, info) => {
  test.setTimeout(90_000)
  const { id } = exampleQuestions()
  const email = await signUpAdmin(page)
  await page.goto('/admin/questions/new')
  await page.getByRole('button', { name: 'Save draft' }).click()
  await expect(page.getByText('Choose a topic that exists.')).toBeVisible()
  await check(page, info, 'admin-editor')

  await page.getByLabel('Id', { exact: true }).fill(`fixture-${id}`)
  await page.getByLabel('Title').fill(`Fixture ${id}`)
  await page.getByLabel('Topic', { exact: true }).selectOption('JavaScript: Functions')
  await page.getByLabel('Level').selectOption('Junior')
  await page.getByLabel('Difficulty').selectOption('1 of 5')
  await page.getByLabel('Question', { exact: true }).fill('A test fixture. Pick **one**.')
  await page.getByLabel('Option 1', { exact: true }).fill('First')
  await page.getByLabel('Option 2', { exact: true }).fill('Second')
  await page.getByLabel('Option 2 is correct').check()
  await page.getByLabel('Explanation').fill('It is a fixture.')
  await page.getByRole('button', { name: 'Save draft' }).click()

  await expect(page.getByRole('heading', { name: `Fixture ${id}`, level: 1 })).toBeVisible()
  await expect(page.getByText('Version 1, draft').first()).toBeVisible()
  await page.getByRole('button', { name: 'Send for review' }).click()
  await confirmAndPublish(page)
  await page.getByRole('button', { name: 'Start a new version' }).click()
  await expect(page.getByRole('heading', { name: 'Edit version 2' })).toBeVisible()
  await page.getByLabel('Title').fill(`Revised ${id}`)
  await page.getByRole('button', { name: 'Save draft' }).click()
  await expect(page.getByRole('heading', { name: `Revised ${id}`, level: 1 })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Version 1, published' })).toBeVisible()
  await expect(page.getByText(new RegExp(`Edited .* by ${email}`))).toBeVisible()
  await check(page, info, 'admin-history')

  // Learners still get version 1.
  await page.goto(`/study/questions/fixture-${id}`)
  await expect(page.getByRole('heading', { name: `Fixture ${id}` })).toBeVisible()
  await expect(page.getByRole('radio')).toHaveCount(2)
})
