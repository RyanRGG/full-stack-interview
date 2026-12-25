import type { RevealedAnswer } from '../lib/api'
import { inline, Prose } from './Prose'

type Result = 'correct' | 'missed' | 'wrong' | undefined

/** The options, before and after the answer is shown. */
export function Options({
  options,
  multiple,
  chosen,
  onChoose,
  answer,
}: {
  options: string[]
  multiple: boolean
  chosen: number[]
  onChoose: (chosen: number[]) => void
  answer?: RevealedAnswer
}) {
  return (
    <fieldset>
      <legend>{multiple ? 'Choose all that apply' : 'Choose one'}</legend>
      <div className="choices">
        {options.map((text, index) => {
          const key = answer?.options[index]
          const picked = chosen.includes(index)
          const result: Result = key && (key.correct ? (picked ? 'correct' : 'missed') : picked ? 'wrong' : undefined)
          return (
            <label className={`choice option ${result ?? ''}`} key={index}>
              <input
                type={multiple ? 'checkbox' : 'radio'}
                name="option"
                checked={picked}
                disabled={!!answer}
                onChange={(event) =>
                  onChoose(
                    !multiple ? [index] : event.target.checked ? [...chosen, index] : chosen.filter((item) => item !== index),
                  )
                }
              />
              <span>
                <span>{inline(text)}</span>{' '}
                {result && <strong>{{ correct: 'Correct', missed: 'Correct, not chosen', wrong: 'Not correct' }[result]}</strong>}{' '}
                {key?.rationale && <small>{inline(key.rationale)}</small>}
              </span>
            </label>
          )
        })}
      </div>
    </fieldset>
  )
}

export function Answer({ answer }: { answer: RevealedAnswer }) {
  return (
    <>
      {answer.answer && (
        <>
          <h3>Model answer</h3>
          <Prose text={answer.answer} />
        </>
      )}
      {answer.rubric.length > 0 && (
        <>
          <h3>A strong answer</h3>
          <ul className="bullets">
            {answer.rubric.map((point) => (
              <li key={point}>{inline(point)}</li>
            ))}
          </ul>
        </>
      )}
      <h3>Explanation</h3>
      <Prose text={answer.explanation} />
      {answer.references.length > 0 && (
        <>
          <h3>Read more</h3>
          <ul className="bullets">
            {answer.references.map((reference) => (
              <li key={reference.url}>
                <a href={reference.url} target="_blank" rel="noreferrer">
                  {reference.title}
                </a>
              </li>
            ))}
          </ul>
        </>
      )}
    </>
  )
}
