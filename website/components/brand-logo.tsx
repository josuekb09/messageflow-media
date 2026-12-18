/* eslint-disable @next/next/no-img-element */

type BrandLogoProps = {
  className?: string;
};

/**
 * The MessageFlow logo: a white "M" with rounded strokes on a blue rounded square.
 * public/brand/logo.svg is the same drawing as the app icon (assets/logo/messageflow.svg),
 * and every favicon and app icon size on the site is rendered from it.
 */
export function BrandLogo({ className }: BrandLogoProps) {
  return <img src="/brand/logo.svg" alt="" width={120} height={120} className={className} />;
}
