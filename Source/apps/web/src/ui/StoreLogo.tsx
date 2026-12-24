import { useState, type ReactNode } from 'react';

interface StoreLogoProps {
  className?: string;
  /** Shown instead when the shop has no logo; nothing by default. */
  fallback?: ReactNode;
}

/**
 * The shop's logo (H94): the picture printed on its documents (H80). Hidden until it is loaded, so
 * a shop without a logo never sees a broken picture. Decorative: the shop's name is in the texts.
 */
export function StoreLogo({ className = '', fallback = null }: StoreLogoProps) {
  const [state, setState] = useState<'loading' | 'shown' | 'none'>('loading');
  if (state === 'none') return fallback;
  return (
    <img
      src="/api/v1/store-logo"
      alt=""
      hidden={state === 'loading'}
      onLoad={() => setState('shown')}
      onError={() => setState('none')}
      className={`max-w-full object-contain ${className}`}
    />
  );
}
