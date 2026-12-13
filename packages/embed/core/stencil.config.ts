import { Config } from '@stencil/core';
import { angularOutputTarget } from '@stencil/angular-output-target';
import { reactOutputTarget } from '@stencil/react-output-target';
import { vueOutputTarget } from '@stencil/vue-output-target';

export const config: Config = {
  // Names the CDN entry: dist/qiklog-embed/qiklog-embed.esm.js
  namespace: 'qiklog-embed',
  // A warm cache changes minified names, and CI compares the committed bundle byte for byte.
  // So does a missing src/components.d.ts, which is why that generated file is committed.
  enableCache: false,
  outputTargets: [
    // One script tag, from qiklog.com today and from an npm CDN later.
    { type: 'dist', esmLoaderPath: '../loader' },
    // Plain modules for bundlers. The framework wrappers import these.
    {
      type: 'dist-custom-elements',
      dir: 'components',
      customElementsExportBehavior: 'auto-define-custom-elements',
      externalRuntime: false,
    },
    reactOutputTarget({ outDir: '../react/src/generated' }),
    vueOutputTarget({
      componentCorePackage: '@qiklog/embed',
      proxiesFile: '../vue/src/generated/components.ts',
      includeImportCustomElements: true,
      customElementsDir: 'components',
    }),
    angularOutputTarget({
      componentCorePackage: '@qiklog/embed',
      outputType: 'standalone',
      customElementsDir: 'components',
      directivesProxyFile: '../angular/src/generated/components.ts',
      directivesArrayFile: '../angular/src/generated/directives.ts',
    }),
  ],
};
