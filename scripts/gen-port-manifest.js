// 生成 docs/port-releases.json: PortWatch The race 榜前三移植层清单, 供启动器绕开匿名 GitHub API 限流。
// 稳妥分阶段: 仅 nvidia 单 exe 镜像到本人仓可切换; foxhound/amd 仅列来源与评分, 暂不提供切换。
// 用法: node scripts/gen-port-manifest.js  (CI 内由 GITHUB_TOKEN 认证; 本地可先 gh auth token 注入)

const fs = require('fs');
const path = require('path');

const OWN_REPO = 'bailu12300/chaomi';
const KEEP_PER_REPO = 3;
const COMMUNITY = 'https://portwatch-vi.xyz/data/community.json';
const OUT = path.join(__dirname, '..', 'docs', 'port-releases.json');

const SOURCES = [
  { rank: 3, source: 'nvidia', repo: 'trustno1-coder/VIctory-NVIDIA', name: 'VIctory-NVIDIA', vendor: 'NVIDIA', kind: 'exe', switchable: true, upstream: true, mirrorPrefix: 'upstream-', note: 'N 卡单 exe, 与现有上游镜像一致, 可直接替换' },
  { rank: 2, source: 'foxhound', repo: 'readmet3xt-lab/foxhound', name: 'foxhound', vendor: 'NVIDIA/AMD', kind: 'zip', switchable: false, upstream: false, mirrorPrefix: '', note: '覆盖包, 壳程序启动方式待验证, 暂不提供切换' },
  { rank: 1, source: 'amd', repo: 'eikkapine/victory-amd', name: 'Eikkapine AMD Build', vendor: 'AMD', kind: 'zip', switchable: false, upstream: false, mirrorPrefix: '', note: 'AMD 专用, 本机 N 卡不可切换' }
];

function headers() {
  const h = { Accept: 'application/vnd.github+json', 'User-Agent': 'chaomi-manifest' };
  if (process.env.GITHUB_TOKEN) h.Authorization = 'Bearer ' + process.env.GITHUB_TOKEN;
  return h;
}

async function getJson(url) {
  const resp = await fetch(url, { headers: headers() });
  if (!resp.ok) throw new Error(url + ' -> HTTP ' + resp.status);
  return resp.json();
}

async function loadScoreMap() {
  const map = {};
  try {
    const data = await getJson(COMMUNITY);
    const builds = data.builds || {};
    for (const e of Object.values(builds)) {
      if (e && e.repo) map[e.repo] = e.lab && typeof e.lab.score === 'number' ? e.lab.score : null;
    }
  } catch (ex) {
    console.warn('community.json 拉取失败, 评分留空: ' + ex.message);
  }
  return map;
}

async function main() {
  const scoreMap = await loadScoreMap();
  const releases = [];

  for (const src of SOURCES) {
    let list = [];
    try {
      list = await getJson(`https://api.github.com/repos/${src.repo}/releases?per_page=${KEEP_PER_REPO}`);
    } catch (ex) {
      console.warn(`跳过 ${src.repo}: ${ex.message}`);
      continue;
    }
    for (const rel of list.slice(0, KEEP_PER_REPO)) {
      const asset = rel.assets && rel.assets[0] ? rel.assets[0] : null;
      const assetName = asset ? asset.name : '';
      let mirrorTag = '';
      let url;
      if (src.switchable && src.mirrorPrefix) {
        mirrorTag = src.mirrorPrefix + rel.tag_name;
        url = `https://github.com/${OWN_REPO}/releases/download/${mirrorTag}/${assetName}`;
      } else {
        url = `https://github.com/${src.repo}/releases/tag/${rel.tag_name}`;
      }
      releases.push({
        rank: src.rank,
        source: src.source,
        repo: src.repo,
        name: src.name,
        upstreamTag: rel.tag_name,
        mirrorTag,
        score: scoreMap[src.repo] != null ? scoreMap[src.repo] : 0,
        vendor: src.vendor,
        kind: src.kind,
        asset: assetName,
        url,
        switchable: src.switchable,
        upstream: src.upstream,
        note: src.note
      });
    }
  }

  const manifest = {
    updated: new Date().toISOString().slice(0, 10),
    note: 'PortWatch The race 榜前三移植层清单。由 Actions 定时重新生成; 启动器读取本文件绕开匿名 GitHub API 限流。switchable=false 的条目仅展示来源与评分, 不提供一键切换。',
    releases
  };

  fs.writeFileSync(OUT, JSON.stringify(manifest, null, 2) + '\n', 'utf8');
  console.log('manifest written: ' + OUT + ' (' + releases.length + ' releases)');
}

main().catch((ex) => { console.error(ex); process.exit(1); });
