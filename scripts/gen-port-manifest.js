// 生成 docs/port-releases.json: PortWatch The race 榜移植层清单, 供启动器绕开匿名 GitHub API 限流。
// 筛选策略:
//   1. 以评测站榜单顺序为准(lab.score 降序, 同分按 testers 降序);
//   2. 逐条校验公开可达且有正式 Release, 无 Release 的跳过, 向后递归补齐;
//   3. 标注是否带 NVIDIA 标签(byVendor.NVIDIA.reports > 0)及 N/AMD 报告数;
//   4. 只收录前 MIN_KEEP 个合格仓库, 每仓取近 KEEP_PER_REPO 个版本。
// 可用判定不在本脚本写死: 启动器按 N 标签 + 报告占比自行推导; 单 exe 直接替换, zip 覆盖包解压覆盖并留快照可回滚, AMD 主导整包在 N 卡机器置灰。
// 用法: node scripts/gen-port-manifest.js  (CI 内由 GITHUB_TOKEN 认证; 本地可先 gh auth token 注入)

const fs = require('fs');
const path = require('path');

const OWN_REPO = 'bailu12300/chaomi';
const KEEP_PER_REPO = 3;   // 每仓保留最近 3 个版本
const MIN_KEEP = 3;        // 目标收录合格仓库数, 不足则向后递归
const COMMUNITY = 'https://portwatch-vi.xyz/data/community.json';
const OUT = path.join(__dirname, '..', 'docs', 'port-releases.json');

// 现有本人仓镜像的上游仓: 单 exe 资产走本人仓镜像直链(可回滚), 其余指向上游 Release 页。
const MIRROR = { 'trustno1-coder/VIctory-NVIDIA': 'upstream-' };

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

// 返回该仓最近 KEEP_PER_REPO 个 release; 不存在/私有/无正式 Release 时返回 null。
async function listReleases(repo) {
  try {
    const rels = await getJson(`https://api.github.com/repos/${repo}/releases?per_page=${KEEP_PER_REPO}`);
    if (!Array.isArray(rels) || rels.length === 0) return null;
    return rels;
  } catch {
    return null;
  }
}

function kindOf(assetName) {
  return /\.exe$/i.test(assetName || '') ? 'exe' : 'zip';
}

function vendorTag(nv, av) {
  const parts = [];
  if (nv > 0) parts.push('NVIDIA');
  if (av > 0) parts.push('AMD');
  return parts.join('/') || '—';
}

async function main() {
  const data = await getJson(COMMUNITY);
  const builds = Object.values(data.builds || {});

  // 仅保留有公开仓库标识、仍在 testing 的条目; 榜单顺序: 评分降序, 同分测试者降序。
  const entries = builds
    .filter((b) => b && b.repo && (b.status ?? 'testing') === 'testing')
    .sort((a, b) => ((b.lab && b.lab.score) || 0) - ((a.lab && a.lab.score) || 0) || (b.testers || 0) - (a.testers || 0));

  const releases = [];
  let picked = 0;

  for (const e of entries) {
    if (picked >= MIN_KEEP) break;
    const rels = await listReleases(e.repo);
    if (!rels) {
      console.warn(`跳过 ${e.repo}: 无公开仓库或无正式 Release`);
      continue;
    }

    const nv = (e.byVendor && e.byVendor.NVIDIA && e.byVendor.NVIDIA.reports) || 0;
    const av = (e.byVendor && e.byVendor.AMD && e.byVendor.AMD.reports) || 0;
    const nTag = nv > 0;
    const mirrorPrefix = MIRROR[e.repo] || '';

    for (const rel of rels.slice(0, KEEP_PER_REPO)) {
      const asset = rel.assets && rel.assets[0] ? rel.assets[0] : null;
      const assetName = asset ? asset.name : '';
      const kind = kindOf(assetName);
      let mirrorTag = '';
      let url;
      if (mirrorPrefix) {
        mirrorTag = mirrorPrefix + rel.tag_name;
        url = `https://github.com/${OWN_REPO}/releases/download/${mirrorTag}/${assetName}`;
      } else if (assetName) {
        // 非镜像仓也拼 GitHub 标准资产直链(公开可匿名下载), 而非 Release 网页。
        url = `https://github.com/${e.repo}/releases/download/${rel.tag_name}/${assetName}`;
      } else {
        url = `https://github.com/${e.repo}/releases/tag/${rel.tag_name}`;
      }
      releases.push({
        rank: picked + 1,
        repo: e.repo,
        name: e.name || e.repo,
        upstreamTag: rel.tag_name,
        mirrorTag,
        score: (e.lab && typeof e.lab.score === 'number') ? e.lab.score : 0,
        nTag,
        nReports: nv,
        aReports: av,
        vendor: vendorTag(nv, av),
        kind,
        asset: assetName,
        url,
        upstream: Boolean(mirrorPrefix)
      });
    }
    picked++;
  }

  const manifest = {
    updated: new Date().toISOString().slice(0, 10),
    note: 'PortWatch The race 榜移植层清单, 由 Actions 定时重新生成; 启动器读取本文件绕开匿名 GitHub API 限流。可用判定: 带 NVIDIA 标签; 单 exe 直接替换, zip 覆盖包解压覆盖并留快照可回滚, AMD 主导整包在 N 卡机器置灰。',
    releases
  };

  fs.writeFileSync(OUT, JSON.stringify(manifest, null, 2) + '\n', 'utf8');
  console.log(`manifest written: ${OUT} (${picked} repos, ${releases.length} releases)`);
}

main().catch((ex) => { console.error(ex); process.exit(1); });
