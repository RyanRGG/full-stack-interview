import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { Navigate } from 'react-router'
import { Brand } from '../components/AppShell'
import { GoalField, InterviewDateField, LevelField, TracksField } from '../components/preferences'
import { fieldError, FormError, onSubmit, SubmitButton } from '../components/ui'
import { ApiError, put, type FieldErrors, type Preferences } from '../lib/api'
import { profileQuery, sessionQuery } from '../lib/queries'

const steps = [
  { title: 'What are you preparing for?', detail: 'Choose every track you want to cover. You can change this later.' },
  { title: 'Which level?', detail: 'This sets what your practice will emphasize.' },
  { title: 'When, and how much?', detail: 'Used for your countdown and weekly goal.' },
]

const stepOfField: Record<string, number> = { skills: 0, targetLevel: 1, weeklyGoalMinutes: 2, interviewDate: 2 }

export function OnboardingPage() {
  const { data: user } = useQuery(sessionQuery)
  const client = useQueryClient()
  const [step, setStep] = useState(0)
  const [missing, setMissing] = useState<FieldErrors>({})
  const [value, setValue] = useState<Preferences>({
    skills: [],
    targetLevel: null,
    interviewDate: null,
    weeklyGoalMinutes: 120,
  })
  const heading = useRef<HTMLHeadingElement>(null)
  const shownStep = useRef(0)

  useEffect(() => {
    if (shownStep.current !== step) heading.current?.focus()
    shownStep.current = step
  }, [step])

  const save = useMutation({
    mutationFn: () => put<Preferences>('/api/profile', value),
    onSuccess: async (saved) => {
      client.setQueryData(profileQuery.queryKey, saved)
      await client.refetchQueries({ queryKey: sessionQuery.queryKey })
    },
    onError: (error) => {
      // Go back to the first step with a rejected answer.
      const rejected = error instanceof ApiError ? Object.keys(error.fields).map((name) => stepOfField[name] ?? 2) : []
      if (rejected.length > 0) setStep(Math.min(...rejected))
    },
  })

  if (user?.onboarded) return <Navigate to="/" replace />

  const change = (next: Preferences) => {
    setMissing({})
    setValue(next)
  }

  const next = () => {
    if (step === 0 && value.skills.length === 0) return setMissing({ skills: 'Choose at least one track.' })
    if (step === 1 && !value.targetLevel) return setMissing({ targetLevel: 'Choose a level.' })
    if (step < 2) return setStep(step + 1)
    save.mutate()
  }

  const field = (name: string) => ({ value, onChange: change, error: missing[name] ?? fieldError(save.error, name) })
  const current = steps[step]

  return (
    <main className="wizard">
      <title>{`${current?.title} · FullStackInterview`}</title>
      <Brand />
      <p className="step-count">
        Step {step + 1} of {steps.length}
      </p>
      <progress value={step + 1} max={steps.length} aria-label="Setup progress" />
      <h1 ref={heading} tabIndex={-1}>
        {current?.title}
      </h1>
      <p>{current?.detail}</p>
      <form onSubmit={onSubmit(save.isPending, next)} noValidate>
        <FormError error={save.error} />
        {step === 0 && <TracksField {...field('skills')} />}
        {step === 1 && <LevelField {...field('targetLevel')} />}
        {step === 2 && (
          <>
            <GoalField {...field('weeklyGoalMinutes')} />
            <InterviewDateField {...field('interviewDate')} />
          </>
        )}
        <div className="actions">
          {step > 0 && (
            <button type="button" className="button button-quiet" onClick={() => setStep(step - 1)}>
              Back
            </button>
          )}
          <SubmitButton pending={save.isPending} pendingLabel="Saving">
            {step < 2 ? 'Next' : 'Finish setup'}
          </SubmitButton>
        </div>
      </form>
    </main>
  )
}
