import { useQuery } from '@tanstack/react-query'
import type { Preferences } from '../lib/api'
import { formatMinutes, levels, toDateValue } from '../lib/format'
import { skillsQuery } from '../lib/queries'
import { Field, LoadError, Loading, TrackGlyph } from './ui'

export interface PreferenceFieldProps {
  value: Preferences
  onChange: (next: Preferences) => void
  error?: string
}

const goals = [60, 120, 180, 300, 600]

export function TracksField({ value, onChange, error }: PreferenceFieldProps) {
  const skills = useQuery(skillsQuery)
  if (skills.error) return <LoadError error={skills.error} retry={skills.refetch} />
  if (!skills.data) return <Loading label="Loading tracks" />

  return (
    <fieldset aria-describedby={error && 'tracks-error'}>
      <legend>Tracks to prepare</legend>
      <div className="choices">
        {skills.data.map((skill) => (
          <label className="choice" key={skill.slug}>
            <input
              type="checkbox"
              checked={value.skills.includes(skill.slug)}
              onChange={(event) =>
                onChange({
                  ...value,
                  skills: event.target.checked
                    ? [...value.skills, skill.slug]
                    : value.skills.filter((slug) => slug !== skill.slug),
                })
              }
            />
            <TrackGlyph slug={skill.slug} />
            <span>
              <strong>{skill.name}</strong>
              <small>{skill.description}</small>
            </span>
          </label>
        ))}
      </div>
      <ErrorText id="tracks-error" error={error} />
    </fieldset>
  )
}

export function LevelField({ value, onChange, error }: PreferenceFieldProps) {
  return (
    <fieldset aria-describedby={error && 'level-error'}>
      <legend>Level you're interviewing for</legend>
      <div className="choices">
        {levels.map((level) => (
          <label className="choice" key={level.value}>
            <input
              type="radio"
              name="level"
              checked={value.targetLevel === level.value}
              onChange={() => onChange({ ...value, targetLevel: level.value })}
            />
            <span>
              <strong>{level.name}</strong>
              <small>{level.detail}</small>
            </span>
          </label>
        ))}
      </div>
      <ErrorText id="level-error" error={error} />
    </fieldset>
  )
}

export function GoalField({ value, onChange, error }: PreferenceFieldProps) {
  // A goal saved some other way still needs an option to show as selected.
  const current = value.weeklyGoalMinutes
  const options = current && !goals.includes(current) ? [...goals, current].sort((a, b) => a - b) : goals
  return (
    <fieldset aria-describedby={error && 'goal-error'}>
      <legend>Weekly practice goal</legend>
      <div className="chips">
        {options.map((minutes) => (
          <label className="chip" key={minutes}>
            <input
              type="radio"
              name="goal"
              checked={current === minutes}
              onChange={() => onChange({ ...value, weeklyGoalMinutes: minutes })}
            />
            <span>{formatMinutes(minutes)}</span>
          </label>
        ))}
      </div>
      <ErrorText id="goal-error" error={error} />
    </fieldset>
  )
}

export function InterviewDateField({ value, onChange, error }: PreferenceFieldProps) {
  return (
    <Field
      label="Interview date (optional)"
      hint="Leave this empty if nothing is scheduled."
      type="date"
      min={toDateValue(new Date())}
      value={value.interviewDate ?? ''}
      onChange={(event) => onChange({ ...value, interviewDate: event.target.value || null })}
      error={error}
    />
  )
}

function ErrorText({ id, error }: { id: string; error?: string }) {
  return error ? (
    <p className="field-error" id={id} role="alert">
      {error}
    </p>
  ) : null
}
