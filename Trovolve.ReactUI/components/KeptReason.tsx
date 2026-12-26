/** Why the original stays rather than this copy, as the service words it: a reason, or a sentence that already says what was kept. */
export function KeptReason({ reason }: { readonly reason: string }) {
  return <>{!reason.startsWith('Kept: ') && 'Original preferred: '}<span className="font-medium text-keep">{reason}</span></>;
}
