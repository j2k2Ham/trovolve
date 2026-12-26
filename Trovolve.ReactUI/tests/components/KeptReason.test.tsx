import { render } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { KeptReason } from '../../components/KeptReason';

describe('why the original stays', () => {
  it('says the reason after what it is a reason for', () => {
    expect(render(<KeptReason reason="Larger file: 3.0 MB vs 1.0 MB" />).container).toHaveTextContent(/^Original preferred: Larger file: 3\.0 MB vs 1\.0 MB$/);
  });

  it('says of an HDR photo that it was kept, and no more', () => {
    expect(render(<KeptReason reason="Kept: the HDR version." />).container).toHaveTextContent(/^Kept: the HDR version\.$/);
  });
});
