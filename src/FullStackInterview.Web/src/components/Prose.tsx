import type { ReactNode } from 'react'

/**
 * Shows question text. It understands blank-line paragraphs, "- " lists, `code` and fenced code
 * blocks, and nothing else. Everything is rendered as text, so content cannot add HTML.
 */
export function Prose({ text }: { text: string }) {
  // Splitting on fences leaves code at every odd position.
  return (
    <div className="prose">
      {text.split(/^```/m).flatMap((part, index) => (index % 2 ? [<Code key={index} source={part} />] : blocks(part, index)))}
    </div>
  )
}

function Code({ source }: { source: string }) {
  const [language = '', ...lines] = source.split('\n')
  // Focusable, so that a keyboard can scroll long lines.
  return (
    <pre tabIndex={0} role="group" aria-label={language ? `${language.trim()} code` : 'Code'}>
      <code>{lines.join('\n').trimEnd()}</code>
    </pre>
  )
}

function blocks(text: string, index: number) {
  return text
    .split(/\n\s*\n/)
    .map((block) => block.trim())
    .filter(Boolean)
    .map((block, position) => {
      const key = `${index}-${position}`
      const lines = block.split('\n')
      return lines.every((line) => line.startsWith('- ')) ? (
        <ul key={key}>
          {lines.map((line, item) => (
            <li key={item}>{inline(line.slice(2))}</li>
          ))}
        </ul>
      ) : (
        <p key={key}>{inline(block)}</p>
      )
    })
}

/** For text that sits inside a label or list item. */
export function inline(text: string): ReactNode[] {
  return text.split(/`([^`]+)`/).map((part, index) => (index % 2 ? <code key={index}>{part}</code> : part))
}
