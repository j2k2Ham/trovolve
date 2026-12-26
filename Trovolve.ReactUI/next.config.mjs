/** @type {import('next').NextConfig} */
const nextConfig = {
  reactStrictMode: true,
  typedRoutes: true,
  // Plain files the service can hand out itself, so that one program is all a computer needs.
  output: 'export',
  // Said outright, as a lock file in a folder above (Neon's tools have left one) would be taken for the page's.
  turbopack: { root: import.meta.dirname }
};

export default nextConfig;
