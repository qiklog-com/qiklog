/**
 * Shiki theme for every code block on the site: docs markdown (astro.config.mjs) and
 * <Code> on pages such as /skill/. Colors follow the site's syntax tokens on the dark code
 * surface (#111318), so a docs block matches the samples on the home page.
 */
const ink = '#111318';
const paper = '#e6e8ec';
const cmd = '#e6e8ec';
const flag = '#a3a8b2';
const url = '#f2f3f5';
const str = '#eab67c';
const key = '#8fc4ea';
const kw = '#c3a1f2';
const type = '#8fd1c9';
const num = '#e8d27a';
const variable = '#c3a1f2';
const punct = '#8d93a0';

/** @type {import('shiki').ThemeRegistration} */
export const qiklogTheme = {
  name: 'qiklog',
  type: 'dark',
  colors: {
    'editor.background': ink,
    'editor.foreground': paper,
  },
  settings: [
    { settings: { foreground: paper, background: ink } },
    { scope: ['comment', 'punctuation.definition.comment'], settings: { foreground: punct, fontStyle: 'italic' } },
    { scope: ['punctuation', 'meta.brace', 'keyword.operator'], settings: { foreground: punct } },
    {
      scope: ['string', 'punctuation.definition.string', 'string.quoted', 'markup.inline.raw', 'markup.raw'],
      settings: { foreground: str },
    },
    // Bare shell arguments stay plain so the command, flags and strings stand out.
    { scope: ['string.unquoted.argument.shell'], settings: { foreground: paper } },
    { scope: ['constant.numeric', 'constant.language', 'constant.character'], settings: { foreground: num } },
    {
      scope: ['keyword', 'storage', 'storage.type', 'storage.modifier', 'keyword.control', 'variable.language'],
      settings: { foreground: kw },
    },
    {
      scope: [
        'entity.name.function',
        'support.function',
        'meta.function-call entity.name.function',
        'entity.name.command',
        'support.function.builtin.shell',
      ],
      settings: { foreground: cmd },
    },
    { scope: ['entity.name.command'], settings: { foreground: cmd, fontStyle: 'bold' } },
    {
      scope: ['support.function.builtin.shell', 'meta.function-call entity.name.function'],
      settings: { foreground: cmd },
    },
    {
      scope: ['entity.name.type', 'entity.name.class', 'support.class', 'support.type', 'entity.name.namespace'],
      settings: { foreground: type },
    },
    {
      scope: [
        'support.type.property-name',
        'meta.object-literal.key',
        'entity.other.attribute-name',
        'variable.other.property',
        'meta.mapping.key string',
        'entity.name.tag.yaml',
        'keyword.other.http',
        'meta.header.http',
      ],
      settings: { foreground: key },
    },
    { scope: ['entity.name.tag', 'constant.other.option', 'constant.other.option.dash'], settings: { foreground: flag } },
    {
      scope: [
        'variable.other.normal.shell',
        'variable.other.special.shell',
        'variable.other.positional.shell',
        'punctuation.definition.variable.shell',
        'variable.other.env',
      ],
      settings: { foreground: variable },
    },
    { scope: ['markup.underline.link', 'string.other.link', 'constant.other.reference.link'], settings: { foreground: url } },
    { scope: ['markup.heading', 'entity.name.section'], settings: { foreground: cmd, fontStyle: 'bold' } },
    { scope: ['markup.bold'], settings: { fontStyle: 'bold' } },
    { scope: ['markup.italic'], settings: { fontStyle: 'italic' } },
    { scope: ['punctuation.definition.list.begin.markdown', 'markup.list punctuation'], settings: { foreground: flag } },
    { scope: ['markup.quote'], settings: { foreground: punct, fontStyle: 'italic' } },
  ],
};

/**
 * Colors a token that is a bare URL the way the landing page does (tok-url). Grammars
 * scope URLs as plain arguments or strings, so a theme alone cannot pick them out.
 * @type {import('shiki').ShikiTransformer}
 */
export const qiklogUrls = {
  name: 'qiklog-urls',
  span(node) {
    const text = node.children?.[0]?.type === 'text' ? node.children[0].value : '';
    if (/^\s*https?:\/\/\S+$/.test(text)) {
      node.properties.style = `color:${url}`;
    }
  },
};
