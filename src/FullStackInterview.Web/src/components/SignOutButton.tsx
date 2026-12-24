import { useMutation } from '@tanstack/react-query'
import { post } from '../lib/api'
import { useIdentityChanged } from '../lib/queries'
import { FormError } from './ui'

export function SignOutButton() {
  const identityChanged = useIdentityChanged()
  const signOut = useMutation({ mutationFn: () => post('/api/auth/logout'), onSuccess: identityChanged })
  return (
    <>
      <FormError error={signOut.error} />
      <button
        type="button"
        className="button button-quiet"
        aria-disabled={signOut.isPending}
        onClick={() => !signOut.isPending && signOut.mutate()}
      >
        Sign out
      </button>
    </>
  )
}
