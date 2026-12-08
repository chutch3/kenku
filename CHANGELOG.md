# CHANGELOG

<!-- version list -->

## v0.39.5 (2026-12-08)

### Bug Fixes

- Retry a stalled page load in the headless browser
  ([#185](https://github.com/chutch3/kenku/pull/185),
  [`ac07445`](https://github.com/chutch3/kenku/commit/ac074456778130b1dc4ef7cd0d7e9a931225f03c))

### Documentation

- Describe the History and Admin layout and where the cleanup routines live
  ([#183](https://github.com/chutch3/kenku/pull/183),
  [`eeea938`](https://github.com/chutch3/kenku/commit/eeea9382128ae56957af01070b4d77985c20812d))

- Describe the provider classes ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Describe the torrent module registration and reconcilers
  ([#184](https://github.com/chutch3/kenku/pull/184),
  [`52e5cda`](https://github.com/chutch3/kenku/commit/52e5cdaf242a981eaefe86b851fd00e4a69cb797))

- Describe the volume resolution layout after the matcher fold
  ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Fix the unresolved XML references and missing param tags in the admin and history controllers
  ([#183](https://github.com/chutch3/kenku/pull/183),
  [`eeea938`](https://github.com/chutch3/kenku/commit/eeea9382128ae56957af01070b4d77985c20812d))

### Refactoring

- Dissolve Maintenance into History, Admin and each cleanup's owner
  ([#183](https://github.com/chutch3/kenku/pull/183),
  [`eeea938`](https://github.com/chutch3/kenku/commit/eeea9382128ae56957af01070b4d77985c20812d))

- Dissolve the cleanup service; completed jobs go to the job store and the handler moves to Admin
  ([#183](https://github.com/chutch3/kenku/pull/183),
  [`eeea938`](https://github.com/chutch3/kenku/commit/eeea9382128ae56957af01070b4d77985c20812d))

- Fold MangaDex's search and volume map into the MangaDex class
  ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Fold the AniList search into the AniList client and rate-limit it
  ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Fold the series rollup and metadata refresh into the series service
  ([`0484426`](https://github.com/chutch3/kenku/commit/048442653ee0555ed8c249d690b74aaf1a2488c7))

- Gather the volume operations into a volume service
  ([`ad4fe7c`](https://github.com/chutch3/kenku/commit/ad4fe7c5250a2f9bce264d959e58d462427100a0))

- Give torrents their own download reconciler and AddTorrents registration
  ([#184](https://github.com/chutch3/kenku/pull/184),
  [`52e5cda`](https://github.com/chutch3/kenku/commit/52e5cdaf242a981eaefe86b851fd00e4a69cb797))

- Give torrents their own download reconciler and registration
  ([#184](https://github.com/chutch3/kenku/pull/184),
  [`52e5cda`](https://github.com/chutch3/kenku/commit/52e5cdaf242a981eaefe86b851fd00e4a69cb797))

- Group the torrent pipeline, split sources by content type and drop Hosting
  ([`a5cfe3f`](https://github.com/chutch3/kenku/commit/a5cfe3fb24955325d3da36f3e9616bf3134e824a))

- Inline the exact volume sources into volume resolution
  ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Inline the series auto-match into volume resolution and retire the series matcher
  ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Look sources up through a registry instead of repeating the search
  ([`43b1e54`](https://github.com/chutch3/kenku/commit/43b1e54d4b4cb5386f13090b3757a60a1cb4f911))

- Make Wikipedia a client class and retire the volume resolver interface
  ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Map entities to DTOs through tested mapper classes
  ([`49fa9e8`](https://github.com/chutch3/kenku/commit/49fa9e8f07961db5732ff1a35a4c622701d80f12))

- Mirror the capability layout in the test projects
  ([`a1bcc01`](https://github.com/chutch3/kenku/commit/a1bcc01484383a187c09746ca286bd202662a250))

- Move chapters and the acquisition path into a Chapters folder
  ([`4a73449`](https://github.com/chutch3/kenku/commit/4a734490b9ad6578ac1e706376ba4227c913fd24))

- Move layout and file-move logic into a library service
  ([`0e45099`](https://github.com/chutch3/kenku/commit/0e45099dee3e1fcf56c12e023aaa1ff57083376d))

- Move the action log to History and the manual triggers to Admin
  ([#183](https://github.com/chutch3/kenku/pull/183),
  [`eeea938`](https://github.com/chutch3/kenku/commit/eeea9382128ae56957af01070b4d77985c20812d))

- Move the AniList client under Sources ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Move the cover-cache sweep into the cover image cache
  ([#183](https://github.com/chutch3/kenku/pull/183),
  [`eeea938`](https://github.com/chutch3/kenku/commit/eeea9382128ae56957af01070b4d77985c20812d))

- Move the leftover-series cleanup into the series service
  ([#183](https://github.com/chutch3/kenku/pull/183),
  [`eeea938`](https://github.com/chutch3/kenku/commit/eeea9382128ae56957af01070b4d77985c20812d))

- Move the orphan source id cleanup into the series service
  ([#183](https://github.com/chutch3/kenku/pull/183),
  [`eeea938`](https://github.com/chutch3/kenku/commit/eeea9382128ae56957af01070b4d77985c20812d))

- Move the orphaned-file cleanup into the library service
  ([#183](https://github.com/chutch3/kenku/pull/183),
  [`eeea938`](https://github.com/chutch3/kenku/commit/eeea9382128ae56957af01070b4d77985c20812d))

- One class per content provider ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Organize the API by capability instead of by technical layer
  ([`feb72bc`](https://github.com/chutch3/kenku/commit/feb72bc099a94bf34f2b39c894cff59ff281a1ff))

- Promote the job runtime to its own Jobs folder
  ([`14e3ce1`](https://github.com/chutch3/kenku/commit/14e3ce16c7bed16bc49353453828ed25ebfc100a))

- Register MangaDex once per interface ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Split candidate ranking out of the series matcher
  ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Split Search from Downloads
  ([`da41af3`](https://github.com/chutch3/kenku/commit/da41af3a5c8a209aa4df46175d3d83aa07696d89))

### Testing

- Give the cleanup handler test the services the handler now needs
  ([#183](https://github.com/chutch3/kenku/pull/183),
  [`eeea938`](https://github.com/chutch3/kenku/commit/eeea9382128ae56957af01070b4d77985c20812d))

- Pin the auto-match and exact-source behaviour of volume resolution
  ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Pin the auto-match score thresholds and id-match commit through volume resolution
  ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))

- Pin which MangaDex entry a series' volumes are read from
  ([#182](https://github.com/chutch3/kenku/pull/182),
  [`69d3276`](https://github.com/chutch3/kenku/commit/69d327664fa55e28713f24687089aa1e34da7559))


## v0.39.4 (2026-12-01)

### Bug Fixes

- Install native build toolchain in the web image stage
  ([#146](https://github.com/chutch3/kenku/pull/146),
  [`53df09a`](https://github.com/chutch3/kenku/commit/53df09a6d5cc2fa2a6674114d1fd8c03354e5a55))

### Chores

- Bump @iconify-json/lucide from 1.2.154 to 1.2.160 in /web/website
  ([#110](https://github.com/chutch3/kenku/pull/110),
  [`01e12c7`](https://github.com/chutch3/kenku/commit/01e12c7e4194d761d026f12ef667b7ceca3e3c75))

- Bump @nuxt/ui from 4.12.0 to 4.13.1 in /web/website
  ([#109](https://github.com/chutch3/kenku/pull/109),
  [`750b83e`](https://github.com/chutch3/kenku/commit/750b83e29bbb5a4e9d4af2567255249d19e89b40))

- Bump happy-dom from 20.9.0 to 21.0.4 in /web/website
  ([#96](https://github.com/chutch3/kenku/pull/96),
  [`a896a73`](https://github.com/chutch3/kenku/commit/a896a736b64f61163b1c44ad607e54b1f45b4059))

- Bump Npgsql in the test project to match the API
  ([`ceb6183`](https://github.com/chutch3/kenku/commit/ceb61833ad88af1f0599bf3f0b7f3c6324390871))

- Bump nuxt-open-fetch from 0.13.5 to 0.13.9 in /web/website
  ([#108](https://github.com/chutch3/kenku/pull/108),
  [`1d9ad3f`](https://github.com/chutch3/kenku/commit/1d9ad3f9a9bde39b118a2daf00de5c6ce3ef0a39))

- Bump PuppeteerSharp from 25.15.0 to 25.19.0
  ([`3dfe2d7`](https://github.com/chutch3/kenku/commit/3dfe2d70b7a002c9c14f274402bcfaeeba054a7c))

- Bump swashbuckle from 10.1.0 to 10.3.1
  ([`bebbcf3`](https://github.com/chutch3/kenku/commit/bebbcf35c1152adc085c4499176e68f68da8cc2a))

- Bump system.drawing.common from 10.0.2 to 10.0.15
  ([`5e69eaf`](https://github.com/chutch3/kenku/commit/5e69eafe0cc9a8ce4a0a6a3c1aea99935cd01163))

- Bump vitest from 4.1.8 to 5.1.0 in /web/website ([#94](https://github.com/chutch3/kenku/pull/94),
  [`81d20c1`](https://github.com/chutch3/kenku/commit/81d20c16c70c88bde874d113b9939339a470e5ee))

- Bump xunit.runner.visualstudio from 3.1.5 to 4.0.1
  ([`af1b93a`](https://github.com/chutch3/kenku/commit/af1b93a0c79c148da4e5374011d6590e604d71bf))

- Centralize dotnet build config and package versions
  ([#133](https://github.com/chutch3/kenku/pull/133),
  [`3a0cfed`](https://github.com/chutch3/kenku/commit/3a0cfed7aba8e454a49abd5f80a2ee596e173bdf))

- Group dependabot minor and patch updates ([#138](https://github.com/chutch3/kenku/pull/138),
  [`cfcdeac`](https://github.com/chutch3/kenku/commit/cfcdeac2f4a8a850fffc35c0159500b857fb222f))

- Ignore microsoft major bumps until the move to net11
  ([#156](https://github.com/chutch3/kenku/pull/156),
  [`1eb510c`](https://github.com/chutch3/kenku/commit/1eb510ce83ef6f5fe424fb47d1bc92929db3fb67))

- Ignore npgsql major bumps until the move to net11
  ([#161](https://github.com/chutch3/kenku/pull/161),
  [`61a8964`](https://github.com/chutch3/kenku/commit/61a8964bfb729de6c448b8775c3f7258caec4287))

- Ignore swashbuckle major bumps until the move to net11
  ([#170](https://github.com/chutch3/kenku/pull/170),
  [`842e799`](https://github.com/chutch3/kenku/commit/842e799e94fa20af92cb20d0631ec7c4c25c89f5))

- Ignore system major bumps until the move to net11
  ([#166](https://github.com/chutch3/kenku/pull/166),
  [`d81557a`](https://github.com/chutch3/kenku/commit/d81557a7bd7671dfe2086631f51426212e95be00))

- Migrate solution to slnx ([#136](https://github.com/chutch3/kenku/pull/136),
  [`a4a10de`](https://github.com/chutch3/kenku/commit/a4a10de5aa76123e6cf2d6b43e7cb25cacf919d1))

- Replace the startup banner art with kenku ([#154](https://github.com/chutch3/kenku/pull/154),
  [`0394d8d`](https://github.com/chutch3/kenku/commit/0394d8da259baca93fd185e8b1ca1b8145c365d5))

- Use an unscoped commit prefix for dependabot ([#160](https://github.com/chutch3/kenku/pull/160),
  [`22eaf3d`](https://github.com/chutch3/kenku/commit/22eaf3dd7b35a61ecb9505a94e9f6defbb6996da))

- **deps**: Bump the nuxt group across 1 directory with 4 updates
  ([#147](https://github.com/chutch3/kenku/pull/147),
  [`0a2a231`](https://github.com/chutch3/kenku/commit/0a2a231b1a252a657456ffcc3e6e103ed205bff5))

- **deps-dev**: Bump the lint-and-types group across 1 directory with 3 updates
  ([#149](https://github.com/chutch3/kenku/pull/149),
  [`b3adea0`](https://github.com/chutch3/kenku/commit/b3adea09768c25033e3924c8c9efab06ca78327c))

- **deps-dev**: Bump the testing group across 1 directory with 2 updates
  ([#148](https://github.com/chutch3/kenku/pull/148),
  [`bf15c56`](https://github.com/chutch3/kenku/commit/bf15c56209255c9396027e95cd9dec44643a76e6))

### Continuous Integration

- Drop comments from the spec check step ([#153](https://github.com/chutch3/kenku/pull/153),
  [`c1761fd`](https://github.com/chutch3/kenku/commit/c1761fd2ca9fdafc2e1942a217d0d710eedc2a04))

- Fail when the committed OpenAPI spec is stale ([#153](https://github.com/chutch3/kenku/pull/153),
  [`c1761fd`](https://github.com/chutch3/kenku/commit/c1761fd2ca9fdafc2e1942a217d0d710eedc2a04))

- Skip startup tasks and image-build spec generation
  ([#155](https://github.com/chutch3/kenku/pull/155),
  [`f60d76f`](https://github.com/chutch3/kenku/commit/f60d76f544763b8e8067f31f5848a8a6aabd6af1))

### Refactoring

- Split tests into unit and integration projects ([#151](https://github.com/chutch3/kenku/pull/151),
  [`240e562`](https://github.com/chutch3/kenku/commit/240e56208e77e4cff568549028ed07194920ab7a))

### Testing

- Name service tests after the method under test ([#132](https://github.com/chutch3/kenku/pull/132),
  [`2837855`](https://github.com/chutch3/kenku/commit/2837855479a56d44fd4bda83583b2045d40f184a))

- Start integration Postgres with Testcontainers ([#152](https://github.com/chutch3/kenku/pull/152),
  [`d56c597`](https://github.com/chutch3/kenku/commit/d56c597102998f28310df0a112ec05d017c30a4e))


## v0.39.3 (2026-12-01)

### Bug Fixes

- Treat volume bundles as tracked in orphaned-file cleanup
  ([#131](https://github.com/chutch3/kenku/pull/131),
  [`2a1d70c`](https://github.com/chutch3/kenku/commit/2a1d70cd7236579b5ff6fa47ba3af5540d3fda04))

### Refactoring

- Inject ChapterFilePlacementService into its reconciler
  ([`dd7a9be`](https://github.com/chutch3/kenku/commit/dd7a9be650d37dbdc253e0cea624ea6bc46e9415))

- Inject job handler dependencies through the constructor
  ([`805ed14`](https://github.com/chutch3/kenku/commit/805ed149a5f34b5d4a398f86c8e99b41f9227af7))

- Inject SeriesJobs as a scoped service
  ([`3e22a6e`](https://github.com/chutch3/kenku/commit/3e22a6ecacc5cdda68608cbae957927c0e6f5eb1))

- Require injected dependencies instead of constructing fallbacks
  ([`a346bb9`](https://github.com/chutch3/kenku/commit/a346bb949113ad60734c3333a8ab07030853ec21))

- Run every reconciler through AddReconciler
  ([`2cfd813`](https://github.com/chutch3/kenku/commit/2cfd81316fc1362d3cbb11d068eaaf2f44370104))

- Run timer-only jobs as schedules on one PeriodicTaskRunner
  ([`6e518f0`](https://github.com/chutch3/kenku/commit/6e518f0952678ed77d1f3e17591dcf03d7eaef9f))

- Send notifications through a NotificationSender service
  ([`6d56557`](https://github.com/chutch3/kenku/commit/6d56557e507138c6b563c1d457df88f279b6ea0f))

- Talk to Kavita and Komga through library server clients
  ([`6f0b692`](https://github.com/chutch3/kenku/commit/6f0b6922797a6a2312f68224018f29f30fb44e62))

### Testing

- Name orphaned-file cleanup tests after the method under test
  ([#131](https://github.com/chutch3/kenku/pull/131),
  [`2a1d70c`](https://github.com/chutch3/kenku/commit/2a1d70cd7236579b5ff6fa47ba3af5540d3fda04))


## v0.39.2 (2026-11-30)

### Bug Fixes

- Version cover URLs by their content-hashed file name
  ([`f83c54c`](https://github.com/chutch3/kenku/commit/f83c54cd1c7c39b0de2308b45edad40fd1a3fc64))


## v0.39.1 (2026-11-30)

### Bug Fixes

- Make browsers revalidate cached series covers
  ([`6249145`](https://github.com/chutch3/kenku/commit/624914534e8ff2a7727bc8659bc2b6853fa0aaf0))


## v0.39.0 (2026-11-30)

### Bug Fixes

- Fetch a series cover once instead of refreshing it on every sync
  ([`853a9c5`](https://github.com/chutch3/kenku/commit/853a9c54af9edd947fbb71ec28618c078765e6e8))

- Read the ComicHubFree series cover from the cover image, not og:image
  ([`e016e4f`](https://github.com/chutch3/kenku/commit/e016e4f4a2d20a264b3bace0ed78381b9097a028))

### Chores

- Bump @iconify-json/lucide from 1.2.152 to 1.2.154 in /web/website
  ([`5519f0a`](https://github.com/chutch3/kenku/commit/5519f0a15edfeef545492eccc54add20c6ab7ae5))

- Bump @playwright/test from 1.60.0 to 1.65.1 in /web/website
  ([`75f1790`](https://github.com/chutch3/kenku/commit/75f1790122568b7a742acab16f7d0c6d6e2064e6))

- Bump ASP.NET Core and EF Core packages to 10.0.15
  ([`1853314`](https://github.com/chutch3/kenku/commit/18533148851ffc1b2c02bb11a37a48eba54a61e3))

- Bump log4net from 3.5.0 to 3.6.0
  ([`977dc34`](https://github.com/chutch3/kenku/commit/977dc3424b6d489e004fcdcac87e4b0ba7228ffa))

### Features

- Add a refresh-cover action for a single series
  ([`99e695b`](https://github.com/chutch3/kenku/commit/99e695b8419127c33c1387b48d6e9be505116a7c))


## v0.38.2 (2026-11-29)

### Bug Fixes

- Group the activity queue by status in run order
  ([#106](https://github.com/chutch3/kenku/pull/106),
  [`61e4630`](https://github.com/chutch3/kenku/commit/61e46305543813bfef9e6632924db0685db01e3b))

- Retry NeedsAttention jobs as a fresh run through one shared path
  ([#104](https://github.com/chutch3/kenku/pull/104),
  [`4cb6f6e`](https://github.com/chutch3/kenku/commit/4cb6f6ec7ed6b38a22ff8f72e5e535ceffcf5ba2))

- Retry parked jobs as a fresh run through one shared path
  ([#104](https://github.com/chutch3/kenku/pull/104),
  [`4cb6f6e`](https://github.com/chutch3/kenku/commit/4cb6f6ec7ed6b38a22ff8f72e5e535ceffcf5ba2))

- Space the job progress text from the series name
  ([#105](https://github.com/chutch3/kenku/pull/105),
  [`bff2347`](https://github.com/chutch3/kenku/commit/bff23470d663baadb0abef9395dc1c1f7e1e1412))

- Stamp retired zombie download jobs as finished ([#104](https://github.com/chutch3/kenku/pull/104),
  [`4cb6f6e`](https://github.com/chutch3/kenku/commit/4cb6f6ec7ed6b38a22ff8f72e5e535ceffcf5ba2))

### Refactoring

- Rename re-arm to retry in job tests ([#104](https://github.com/chutch3/kenku/pull/104),
  [`4cb6f6e`](https://github.com/chutch3/kenku/commit/4cb6f6ec7ed6b38a22ff8f72e5e535ceffcf5ba2))

- Replace OnParked with a retryIfNeedsAttention flag and trim comments
  ([#104](https://github.com/chutch3/kenku/pull/104),
  [`4cb6f6e`](https://github.com/chutch3/kenku/commit/4cb6f6ec7ed6b38a22ff8f72e5e535ceffcf5ba2))

- Trim comments in the activity queue change ([#106](https://github.com/chutch3/kenku/pull/106),
  [`61e4630`](https://github.com/chutch3/kenku/commit/61e46305543813bfef9e6632924db0685db01e3b))

### Testing

- Move pure-function tests from component to unit
  ([#102](https://github.com/chutch3/kenku/pull/102),
  [`21e3cb2`](https://github.com/chutch3/kenku/commit/21e3cb2032a59dd2458ebd16209aaa8a05f530d1))


## v0.38.1 (2026-11-13)

### Bug Fixes

- Write the log file under APP_DATA
  ([`480347a`](https://github.com/chutch3/kenku/commit/480347abaeaaa2b7ece28cf0f366516548c9de63))

### Chores

- Bump @iconify-json/lucide from 1.2.69 to 1.2.152 in /web/website
  ([`e373e93`](https://github.com/chutch3/kenku/commit/e373e934f3105a6cf05ebe17c765ddf8af81a354))

- Bump @nuxtjs/mdc from 0.18.0 to 0.23.2 in /web/website
  ([`2291136`](https://github.com/chutch3/kenku/commit/229113659bc21a50146861b5b272a4903be73b10))

- Bump @vue/test-utils from 2.4.10 to 2.5.1 in /web/website
  ([`3aebcf1`](https://github.com/chutch3/kenku/commit/3aebcf1c3ef663b4dd9cce858b80851dd83a53b2))

- Bump actions/checkout from 4 to 7
  ([`7b310aa`](https://github.com/chutch3/kenku/commit/7b310aa7e158dbf9410dfe4089164f62d2e1c774))

- Bump actions/setup-dotnet from 5 to 6
  ([`221102b`](https://github.com/chutch3/kenku/commit/221102bd5ac84ef6424b63914fb15a44cfcb0888))

- Bump actions/setup-node from 4 to 7
  ([`08ccdfc`](https://github.com/chutch3/kenku/commit/08ccdfc7e7d6ac9b0a407e1af5806a0170a81a36))

- Bump Asp.Versioning.Mvc.ApiExplorer from 8.1.1 to 10.2.1
  ([`640c9c6`](https://github.com/chutch3/kenku/commit/640c9c62906d656a0a52de9c6dd88ffbe4d0c92b))

- Bump better-sqlite3 from 12.4.1 to 13.0.3 in /web/website
  ([`6cf2f32`](https://github.com/chutch3/kenku/commit/6cf2f32dfa28f0da2b37ee9090f1fbbb337e09e9))

- Bump docker/build-push-action from 6.18.0 to 7.4.0
  ([`0d9b0a7`](https://github.com/chutch3/kenku/commit/0d9b0a78253ddb4950287a0590bf492e0d51f8d3))

- Bump docker/setup-buildx-action from 3.12.0 to 4.4.1
  ([`9884c27`](https://github.com/chutch3/kenku/commit/9884c273ff02d0f0ee52f9d93be452c83e770ee0))

- Bump docker/setup-qemu-action from 3.7.0 to 4.4.0
  ([`e58dec8`](https://github.com/chutch3/kenku/commit/e58dec8a1b446f1cdfb8484e34a54474d087b868))

- Bump eslint to 10 with @nuxt/eslint 1.17
  ([`ca26a84`](https://github.com/chutch3/kenku/commit/ca26a842980e9e7c4abf95b1e3b5e7ffd307bcb0))

- Bump GitInfo from 3.6.0 to 3.6.1
  ([`bd0498a`](https://github.com/chutch3/kenku/commit/bd0498a987221895f8a263fd73ff913647a6d88a))

- Bump HtmlAgilityPack from 1.12.4 to 1.13.1
  ([`0576a49`](https://github.com/chutch3/kenku/commit/0576a499a74133092193034839d13446629be79e))

- Bump LinkDotNet.BuildInformation from 2.1.2 to 2.2.0
  ([`80b75b5`](https://github.com/chutch3/kenku/commit/80b75b5918e7832194d83f3405902e867e5f5f97))

- Bump log4net from 3.3.0 to 3.5.0
  ([`2772898`](https://github.com/chutch3/kenku/commit/27728984f43ca37c54b99ceaf78b65dec6f4d910))

- Bump nuxt to 4.6 and @nuxt/ui to 4.12
  ([`ccf7b46`](https://github.com/chutch3/kenku/commit/ccf7b460988e98379ab1aca63c211a86d6a8dba0))

- Bump PuppeteerSharp to 25.15.0
  ([`23b45e1`](https://github.com/chutch3/kenku/commit/23b45e15dbf2a5953c03af6308a9837971bb6df1))

- Bump python-semantic-release/python-semantic-release from 10.5.3 to 10.7.0
  ([`d1d87ce`](https://github.com/chutch3/kenku/commit/d1d87ce68b1199873f8a290225ae8ec7410ef72f))

- Bump the EF Core packages to 10.0.8
  ([`aa35fee`](https://github.com/chutch3/kenku/commit/aa35fee74905643dfcae212ebb06267953e8be4a))

- Bump vue-tsc from 2.2.12 to 3.3.14
  ([`2f153c2`](https://github.com/chutch3/kenku/commit/2f153c277be52f62432714fb5942ee8e12d81858))

- Hold dependabot on better-sqlite3 12
  ([`e4aa39f`](https://github.com/chutch3/kenku/commit/e4aa39f1a12318c260ae86740f8461aa3e57cbf4))


## v0.38.0 (2026-11-12)

### Bug Fixes

- Download ComicHubFree pages past its cached placeholder
  ([`c854a3b`](https://github.com/chutch3/kenku/commit/c854a3b964484ff306b0b113dca60beed370fdf5))

- Drop --single-process from Chromium, which cannot host a browser context per render
  ([`3cc8823`](https://github.com/chutch3/kenku/commit/3cc882399f6e3e4959a20020b5fbe0ad6a7eb894))

- Fail an archive download that returns a web page instead of a file
  ([`7a21041`](https://github.com/chutch3/kenku/commit/7a2104130682a42011df2e3c25bfd14fda6e10c1))

- Fetch the real bytes with the solved cookie instead of FlareSolverr's rendered page for image
  requests
  ([`f9e8319`](https://github.com/chutch3/kenku/commit/f9e8319a18d30ce39f421b093cd9245875b133d8))

- Isolate each headless render's browser state and let renders wait for a selector
  ([`7758b86`](https://github.com/chutch3/kenku/commit/7758b863c26c2ee7207cd8a3dd65cf1a9c29d157))

- Keep other sources' results when one source's search fails
  ([`bc92160`](https://github.com/chutch3/kenku/commit/bc92160147a39a515d7073758c8dcce6a51dc5e0))

- Report the server's own status when a request fails
  ([`d384bb6`](https://github.com/chutch3/kenku/commit/d384bb62fa7ca9f3b150c776b6cbe7e5b85b5a0b))

### Continuous Integration

- Pin web checks to ubuntu-24.04, where Playwright can install its browser
  ([`51caec6`](https://github.com/chutch3/kenku/commit/51caec678da66dbd790c98b42099a3fb930c31a3))

- Run the headless-browser tests in API checks
  ([`33c32e4`](https://github.com/chutch3/kenku/commit/33c32e46225b4dac3905e09161f7cd63c1676610))

- Stop publishing linux/arm/v7, which Alpine no longer ships chromium for
  ([`2852ee9`](https://github.com/chutch3/kenku/commit/2852ee9c8b0702a6e699975efb0806a40e1fb0b8))

### Documentation

- Remove stale planning notes and UX-review screenshots
  ([`3545279`](https://github.com/chutch3/kenku/commit/3545279126667fe92e8fc1de11bad896d1852628))

### Features

- Add the Comix source
  ([`bce22a4`](https://github.com/chutch3/kenku/commit/bce22a4e372ea07efed4c61deb1b24f3f4f770c8))

- Let a source be off by default until someone turns it on
  ([`1576f9d`](https://github.com/chutch3/kenku/commit/1576f9d7cec2f0983943fb85821300437ba97c4b))

- Log a browser-rendered page's failed data requests
  ([`ddffc2f`](https://github.com/chutch3/kenku/commit/ddffc2f0a3e57a10a8200aba8abb6a5b5c7c41af))

- Request every MangaDex content rating
  ([`8132a46`](https://github.com/chutch3/kenku/commit/8132a46ab3616176a5fb3b4a60e150644dbbbe39))

### Refactoring

- Cap concurrent browser pages with a semaphore instead of polling
  ([`7464c9e`](https://github.com/chutch3/kenku/commit/7464c9eaf8e148c6a409dea7d8980b3bff5c5f72))

- Drop redundant content-rating comments
  ([`9adcd3b`](https://github.com/chutch3/kenku/commit/9adcd3b09ea74095c7b81c8f71179a2a09a42dc2))

- Replace ChromiumRequester with a shared DI-singleton headless browser
  ([`f08817a`](https://github.com/chutch3/kenku/commit/f08817a8c80971b3bf40aa20f439f5c18666f1a9))

- Replace the FlareSolverr fallback with a shared challenge solver
  ([`3867149`](https://github.com/chutch3/kenku/commit/3867149844358c6089147f332d5684ed8f204a73))


## v0.37.4 (2026-06-26)

### Bug Fixes

- Retire download jobs whose chapter is already satisfied so failed downloads don't zombie the
  series status
  ([`1b1f8f6`](https://github.com/chutch3/kenku/commit/1b1f8f6f4dbe7401f59654f90ce751a2e51b1213))

### Documentation

- Drop stale legacy-worker references from the shared domain services
  ([`4237c32`](https://github.com/chutch3/kenku/commit/4237c32b86660b4b810c2999bf989145e47b329c))

### Testing

- Prove the zombie-job GC on real Postgres via the rollup outcome, and assert the kept job by key
  ([`63a37fa`](https://github.com/chutch3/kenku/commit/63a37fa3ce72dd5bc16bd67d3f3cb9053e132251))

- Scope the dispatcher log-capture to its own logger so it isn't flaky under parallel runs
  ([`c71a80a`](https://github.com/chutch3/kenku/commit/c71a80adc7c46904b706b2a3844b80c4795ca6dd))


## v0.37.3 (2026-06-26)

### Bug Fixes

- Fold the chapter into the chapter source-id key so re-used connector ids never collide on
  PK_ChapterSourceIds
  ([`7ed53f4`](https://github.com/chutch3/kenku/commit/7ed53f4d6e7e6330cec202b8221e839d534a5065))


## v0.37.2 (2026-06-26)

### Bug Fixes

- Dedup chapter source-ids against the whole table so re-listed and cross-series uploads never
  duplicate-key the sync
  ([`f5d202d`](https://github.com/chutch3/kenku/commit/f5d202d2bd795a15f3c59e692f79332aece4c8c7))


## v0.37.1 (2026-06-24)

### Bug Fixes

- Collapse chapter uploads sharing a source-id key to avoid a duplicate-key save on sync
  ([`bdcfea1`](https://github.com/chutch3/kenku/commit/bdcfea1e43a9bc566b3de93b018ee9902ccf0597))

- Drop the ComicHubFree image cache-buster — the site now 404s query strings, making downloads worse
  ([`948ef59`](https://github.com/chutch3/kenku/commit/948ef59614453cc073a6ad0bf1edf9b72701b340))

- Throttle ComicHubFree to 20 requests/min per host to avoid its burst-triggered IP flagging
  ([`305d5a0`](https://github.com/chutch3/kenku/commit/305d5a0d8ede9ba48f2913929334e1e0a4105616))


## v0.37.0 (2026-06-24)

### Features

- Emit full primary/secondary/neutral shade ramps so all themed components recolor
  ([`effcc91`](https://github.com/chutch3/kenku/commit/effcc91dbbc7b93e14781d840dfc7c09af6edfc9))

- Give themes distinct ambient moods via a per-theme atmosphere profile
  ([`40559e6`](https://github.com/chutch3/kenku/commit/40559e6e1830e2adad17c467bc210ac9211c0e98))

- Recolor the logo and atmosphere accents from the active theme
  ([`a91890b`](https://github.com/chutch3/kenku/commit/a91890ba20330604c86daa6c3f492b29d2d8ebae))

- Show a live theme preview in the picker instead of plain swatches
  ([`0246366`](https://github.com/chutch3/kenku/commit/02463661d811e132c3f495f7568708ab2f0d14ad))

- Theme library status indicators - themed primary while active, semantic success/error otherwise
  ([`ab83452`](https://github.com/chutch3/kenku/commit/ab83452b40c0c61f938875b2f926f44909e47325))


## v0.36.1 (2026-06-24)

### Bug Fixes

- Give generated themes full Karasu token parity so backgrounds, surfaces and dark mode work
  ([`700e139`](https://github.com/chutch3/kenku/commit/700e139a634fb2464fdfde15725f057e2450e91b))

- Send a reader referer and cache-buster on ComicHubFree image downloads to dodge poisoned
  placeholders
  ([`b32e8d9`](https://github.com/chutch3/kenku/commit/b32e8d9246f5bf5ff1aff088a21b564b6f35a68a))


## v0.36.0 (2026-06-24)

### Chores

- Remove resolved tech-debt doc and the stale duplicate migration script
  ([`388e65a`](https://github.com/chutch3/kenku/commit/388e65a427b00fb708edc74bc3ee71825260e6a4))

- Remove unused blahaj.png inherited from the Tranga import
  ([`466010b`](https://github.com/chutch3/kenku/commit/466010bdb91067e9df6239e49dec7a194ab391ac))

- Remove unused ScopeNotSetException
  ([`aaa31aa`](https://github.com/chutch3/kenku/commit/aaa31aa096b38fa7b8e5fc736b7a4a00825c376b))

### Features

- Add a build-your-own custom theme with live contrast warning
  ([`7041d82`](https://github.com/chutch3/kenku/commit/7041d82a1cd32dcf3fd14de42eaee8e9256220e9))

- Add a theme picker to the Settings appearance tab
  ([`6806e91`](https://github.com/chutch3/kenku/commit/6806e91e33bec550c038ce9aaa79f658d00cbcd6))

- Add the full theme catalog (21 cause and heritage palettes) with a contrast audit
  ([`76f37b0`](https://github.com/chutch3/kenku/commit/76f37b0223dcb93cb0a5ca01d2bb4c218a93d03d))

- Add the pure theme generator (color ramps, surface derivation, WCAG contrast)
  ([`af0888a`](https://github.com/chutch3/kenku/commit/af0888a56e2d94ab2af022aade6b4a6d4a3ee3aa))

- Generate theme catalog CSS from a registry and wire the trans-pride pilot
  ([`c38826b`](https://github.com/chutch3/kenku/commit/c38826b24751a55e19e10d8668f5ca3717eb1025))

- Persist the selected theme and apply it before paint (no flash)
  ([`b08b491`](https://github.com/chutch3/kenku/commit/b08b491381fe73fbbd6b923596627f12c7c22eec))

### Refactoring

- Extract ThemeSwatches and align theme cookie naming with the app convention
  ([`34f918a`](https://github.com/chutch3/kenku/commit/34f918a784a42dc8338b93f5b6e3be350fe9e9ee))

- Scope the Karasu theme tokens under data-theme as the default
  ([`1625680`](https://github.com/chutch3/kenku/commit/1625680894742cca3e09ca19331a70adf8a8e5a1))

### Testing

- Add theme persistence and custom-theme e2e plus a theming doc
  ([`376dae7`](https://github.com/chutch3/kenku/commit/376dae78d206c51283576e49a1fffe53eeb2dfb1))


## v0.35.0 (2026-06-23)

### Refactoring

- Rename Chapter.ParentMangaId column to ParentSeriesId
  ([`9242d34`](https://github.com/chutch3/kenku/commit/9242d3433c786ee7032db87e7fcf1a0b5e2bae01))

- Rename the MangaConnectorName column and API field to SeriesSourceName
  ([`6b1fcb2`](https://github.com/chutch3/kenku/commit/6b1fcb2dfc2832c85086e113d185ecc55ea13ac0))

- Rename the MangaId columns, DTO fields and routes off the legacy Manga naming
  ([`74f62d7`](https://github.com/chutch3/kenku/commit/74f62d7dd145d89b06508d510295a13afbfefe57))

- Rename the remaining legacy Manga identifiers to Series across the API and frontend
  ([`7c18214`](https://github.com/chutch3/kenku/commit/7c1821437c5beeb374b771be70d3e39048d807b2))

- Rename the source-id and author-join tables off the legacy Manga naming
  ([`45b9223`](https://github.com/chutch3/kenku/commit/45b92232b100df2811c74fe0593cdb54e70ec193))


## v0.34.1 (2026-06-23)

### Bug Fixes

- Gate force-download to downloaded chapters and consolidate the download enqueue and chapter DTO
  paths
  ([`e8214c1`](https://github.com/chutch3/kenku/commit/e8214c1c7163b3782451390598d4190edba10bf8))


## v0.34.0 (2026-06-23)

### Bug Fixes

- Detect and drop placeholder pages from downloads, flag incomplete chapters
  ([`c687f1a`](https://github.com/chutch3/kenku/commit/c687f1a5eab9c05f9e4b5f7dba27b00f76198103))

### Features

- Flag incomplete chapters and wire up the force (re)download button
  ([`d6e0e83`](https://github.com/chutch3/kenku/commit/d6e0e83b9ad9984c28dfe3336712b075b0254a57))


## v0.33.1 (2026-06-23)

### Bug Fixes

- Retitle the indexers card and move manual-indexer add/edit into a modal for consistency
  ([`3b43749`](https://github.com/chutch3/kenku/commit/3b4374987f4b6dd45437c1428e532044d7bd1ada))


## v0.33.0 (2026-06-23)

### Chores

- Add test-results to .gitignore
  ([`f92a45a`](https://github.com/chutch3/kenku/commit/f92a45a73f0f9d10bc1c02370b3bd67279199737))

- Stop tracking .claude and add it to .gitignore
  ([`056fd53`](https://github.com/chutch3/kenku/commit/056fd536584f4a5bdcf8a2657ba152284c56c880))

### Documentation

- Move schema ER diagram out of contributing into docs/SCHEMA.md
  ([`e4ed952`](https://github.com/chutch3/kenku/commit/e4ed952b4fce55e031383dfe3da1e6365784276d))

- Refresh api contributing guide and trim resolved technical-debt items
  ([`4549100`](https://github.com/chutch3/kenku/commit/454910045bddbe434e4959e457765a76dd11dcee))

- Replace tranga db diagram with a mermaid ER and refresh api contributor docs
  ([`a08ca2b`](https://github.com/chutch3/kenku/commit/a08ca2b4041e9dd6e86f990433f2ac1f55371ee1))

- Replace tranga screenshots with current kenku UI (library, discover, search)
  ([`ac131e7`](https://github.com/chutch3/kenku/commit/ac131e70cd0934a687203d53097a1a21ad9f32f8))

### Features

- Add a settings editor for manual (non-Prowlarr) Torznab indexers
  ([`3b0b498`](https://github.com/chutch3/kenku/commit/3b0b4987e68793dcb96ae6d41c9ecdaa1e6742f2))

### Refactoring

- Rename the Mangas table to Series via a non-destructive migration
  ([`76b1f6c`](https://github.com/chutch3/kenku/commit/76b1f6cb69d1906acfd677fc8f48e18eec1b2a71))


## v0.32.1 (2026-06-23)

### Bug Fixes

- Guard null chapter SourceIds when enabling download on a merged series add
  ([`bbb9dbe`](https://github.com/chutch3/kenku/commit/bbb9dbecc355c129bfc387eb81d8ab587d5442c9))


## v0.32.0 (2026-06-22)

### Bug Fixes

- Proxy MangaDex discover covers through the backend so they stop blanking
  ([`7b4f4de`](https://github.com/chutch3/kenku/commit/7b4f4de6c3748b7ec28bcd18506f912160c5c70d))

### Features

- Add a Popular comics discovery rail from ComicHubFree
  ([`2522aef`](https://github.com/chutch3/kenku/commit/2522aef07b76be05ee76c060dff36aca8a835258))

- Add DC and Marvel discovery rails from GetComics category archives
  ([`5febe9a`](https://github.com/chutch3/kenku/commit/5febe9a27828c085652e640980cf9cbe67e86e82))


## v0.31.0 (2026-06-22)

### Features

- Add a DiscoveryRails denylist setting for toggling discover rails
  ([`9ab6a83`](https://github.com/chutch3/kenku/commit/9ab6a832f0dcd8c0b70b934f94a0baf930c5b08b))

- Add a rail toggle list in settings backed by a RailCatalog endpoint
  ([`71afdc1`](https://github.com/chutch3/kenku/commit/71afdc1a523ae93a54f7eb0035b95ee99d13b4f1))

- Add AniListRailProvider exposing the AniList shelves as discovery rails
  ([`ae15e12`](https://github.com/chutch3/kenku/commit/ae15e12dd674e5837f14efe6409595a5cbe3e22d))

- Add GET /v2/Discover/Rails returning enabled rails in fixed order
  ([`e106b45`](https://github.com/chutch3/kenku/commit/e106b451d3f39b5121f5e4a17f32725ac4e1c1a3))

- Add MangaDex Popular and Latest discovery rails via the connector
  ([`3f8f9b2`](https://github.com/chutch3/kenku/commit/3f8f9b2929ffee32d19fb9cc9fb6252ac6b5eda2))

- Make the discover community feeds editable in settings
  ([`9133745`](https://github.com/chutch3/kenku/commit/91337453adcb87468434bf88226e9869cdf657d9))

- Render discover from the data-driven /Discover/Rails endpoint
  ([`9b80e32`](https://github.com/chutch3/kenku/commit/9b80e322999dee69b0c8797fb290565387ecce10))

- Surface genre/theme tags as chips on discovery cards
  ([`3e71243`](https://github.com/chutch3/kenku/commit/3e7124326aafa6377358eaa92b799e862a55646d))

### Refactoring

- Delete the per-rail discover endpoints replaced by /Discover/Rails
  ([`c51283b`](https://github.com/chutch3/kenku/commit/c51283b825da61f2c9ba3e24d2319a90389ca632))

- Drop dead clock param, add rail-order tie-break, clarify mangadex rating comment
  ([`82c40a1`](https://github.com/chutch3/kenku/commit/82c40a1a4766b765d3b03412fdb13bdd479cf078))

- Generalize ILatestSeriesProvider to IDiscoveryRailProvider with declared rails
  ([`08e8f18`](https://github.com/chutch3/kenku/commit/08e8f188bcca6e7f1bb475b926ad1f28b440ebbf))


## v0.30.2 (2026-06-22)

### Continuous Integration

- Allow forcing a release level via release workflow dispatch
  ([`4ffcfe6`](https://github.com/chutch3/kenku/commit/4ffcfe60d36489a73f59391aadffa97c24f708f4))

### Refactoring

- Move the manga/comics toggle from the header onto the Add Series page
  ([`1196e60`](https://github.com/chutch3/kenku/commit/1196e6097d33294aa399f96014ee08ab1085536d))


## v0.30.1 (2026-06-21)

### Bug Fixes

- Register IndexerCooldown before the torrent gate so Settings works with torrents off
  ([`6ce10f6`](https://github.com/chutch3/kenku/commit/6ce10f628949b6919d451d0c1e74d755e7f4c2f1))


## v0.30.0 (2026-06-21)

### Bug Fixes

- Don't let the manga/comics toggle hide settings config or discover rails
  ([`167a390`](https://github.com/chutch3/kenku/commit/167a390fee381fb1b792ba24b872f5c77ec6177b))

- Make series result cards keyboard-operable
  ([`82cd5c5`](https://github.com/chutch3/kenku/commit/82cd5c5a77d147fe6eb4ed3b5246900a52c32a12))

- Polish add modal — chapter pluralization, clamped errors, toggle a11y group
  ([`0be67d5`](https://github.com/chutch3/kenku/commit/0be67d5c20c596691795cfef274333a45ad20ace))

- Stop telling comics with a configured library to set one up
  ([`f5b25fc`](https://github.com/chutch3/kenku/commit/f5b25fcd8d70d87fc4b512394fd13964c90968ae))

### Features

- Clarify the add buttons and hide them until a library is set up
  ([`88be1a4`](https://github.com/chutch3/kenku/commit/88be1a46d842008c8c60452d0fa7fc4b47154e67))

### Refactoring

- Always show the torrent config cards instead of gating their visibility
  ([`d6d13d9`](https://github.com/chutch3/kenku/commit/d6d13d9b182e6827ef569737eb8200b6a12662e2))

### Testing

- Unmount the add-series modal between cases to avoid teardown rejections
  ([`ec18378`](https://github.com/chutch3/kenku/commit/ec18378bfe2f45df11cd9f4fa9ab899d0dd85789))


## v0.29.0 (2026-06-20)

### Bug Fixes

- Keep the discover cover when adding a series instead of swapping to the connector's
  ([`2b8b853`](https://github.com/chutch3/kenku/commit/2b8b85365133d74501d736f4810f9588586b71b6))

- Only show the download chooser for choice-parked jobs, not transient failures
  ([`359803f`](https://github.com/chutch3/kenku/commit/359803fb9c16dca37490809017e0f22c11d3a0d6))

### Features

- Add a manga/comics mode toggle in the header
  ([`a0ede2c`](https://github.com/chutch3/kenku/commit/a0ede2c223f2a7f4f576305f1edd10179d52ccad))

- Add a master torrent feature toggle, off by default
  ([`a824688`](https://github.com/chutch3/kenku/commit/a82468844f366b6857c626faba4606d42b0065d3))

- Add a media-type filter to the library, defaulting to all
  ([`b8926f5`](https://github.com/chutch3/kenku/commit/b8926f51ea90f45906ef412b0e5149e31b837c10))

- Choose the manga library layout when adding a series
  ([`8c8cb78`](https://github.com/chutch3/kenku/commit/8c8cb78cf86899f5a974a01cab2459743f6302cf))

- Collapse duplicate search results across sources into one row
  ([`54298fd`](https://github.com/chutch3/kenku/commit/54298fd3edb9f5d28d7f445aff828ef325da2d9e))

- Filter search sources by download language instead of just sorting
  ([`c4a4dcb`](https://github.com/chutch3/kenku/commit/c4a4dcbd0b01f7a7e72c54829123bd530dca52f5))

- Rank cover writes by source so backfills don't clobber connector or user covers
  ([`2e1237f`](https://github.com/chutch3/kenku/commit/2e1237f7d8e365936261aa5f9c20e8da0d7494bb))

- Scope discover to the active manga/comics mode
  ([`1c93049`](https://github.com/chutch3/kenku/commit/1c930492e368d1ab33ebabb16138a8a6feca06b2))

- Scope search to the active manga/comics mode
  ([`aa0a65b`](https://github.com/chutch3/kenku/commit/aa0a65b1bc5111eab0810d25ef221363042982f4))

- Skip metadata refresh for completed and cancelled series
  ([`056d112`](https://github.com/chutch3/kenku/commit/056d11245715dcfa6c9bdcc688db3c4efd607612))

- Surface a per-series history timeline on the series page
  ([`fc9f5e5`](https://github.com/chutch3/kenku/commit/fc9f5e59e1de5d8decdb49299c8b0f30e8df30a5))

### Refactoring

- Remove cross-slice duplication and reset job failure kind per attempt
  ([`8c6dc55`](https://github.com/chutch3/kenku/commit/8c6dc5540737828a03ba204913580606810bc555))

### Testing

- Include contentType in the add-series e2e connector stub
  ([`6e9f954`](https://github.com/chutch3/kenku/commit/6e9f9541a851627368dd9705519399770d1324b1))


## v0.28.1 (2026-06-15)

### Bug Fixes

- Replace default settings collections on load instead of appending
  ([`d92f133`](https://github.com/chutch3/kenku/commit/d92f133b5a06c1815b48fe4af78d91078f3bfb0f))


## v0.28.0 (2026-06-15)

### Features

- Skip syncing series that are finished publishing and fully downloaded
  ([`3de65b0`](https://github.com/chutch3/kenku/commit/3de65b08eef860994897b5f9be6faf47ec0a578e))


## v0.27.3 (2026-06-15)

### Bug Fixes

- Reconcile duplicate chapter sources left by connector id rescoping
  ([`a9b2ff5`](https://github.com/chutch3/kenku/commit/a9b2ff59c2f717b343f8d2d2a23fa70084e96ade))


## v0.27.2 (2026-06-15)

### Bug Fixes

- Backfill scan groups and titles on existing chapters during sync
  ([`9bdc76d`](https://github.com/chutch3/kenku/commit/9bdc76de69ea0c6b342322ddd2fed3d3b880703e))


## v0.27.1 (2026-06-15)

### Bug Fixes

- Clear chapter title when uploads of the same number disagree
  ([`4c68029`](https://github.com/chutch3/kenku/commit/4c68029a960694f31eea8833cc8870323b861d7f))

### Refactoring

- Drop orphaned chapter download endpoint and align per-source route
  ([`d02a098`](https://github.com/chutch3/kenku/commit/d02a0980ef99aefc5e02df5e9c15795516ee7214))


## v0.27.0 (2026-06-15)

### Bug Fixes

- Keep settings tabs mounted during background refetch
  ([`1c18609`](https://github.com/chutch3/kenku/commit/1c1860921f08264ed2bccec6e225283b136c5e21))

### Features

- Capture mangadex scan group and language per chapter source
  ([`1c01d53`](https://github.com/chutch3/kenku/commit/1c01d53c50aaa4733e69ef735ca5f56c08e9b669))

- Let users choose which chapter upload to download
  ([`2ebc6c0`](https://github.com/chutch3/kenku/commit/2ebc6c080529531bc8b8be227a1a844369bac331))

- Select a specific chapter upload to download by source key
  ([`444a264`](https://github.com/chutch3/kenku/commit/444a2649c158f74929b582a9e5ef0c0053bba588))


## v0.26.0 (2026-06-15)

### Features

- Add recently-updated and needs-attention library sorts
  ([`6b34998`](https://github.com/chutch3/kenku/commit/6b34998015224075b5a2dbcd6669a1866e1734a5))

- Clarify search sources, surface errors, and add a discover prompt
  ([`03585e7`](https://github.com/chutch3/kenku/commit/03585e7c17628597a30726ae8ff9ab9fc6652a9c))

- Hoist download sources and collapse advanced on series detail
  ([`ef165b7`](https://github.com/chutch3/kenku/commit/ef165b73121753f864e76fd7b3ab612ec4bcb709))

- Make queue rows keyboard-operable and label icon-only buttons
  ([`1692083`](https://github.com/chutch3/kenku/commit/1692083c34cdcf325fc6553f0cd62693e34c8699))

- Show a persistent Add affordance on discover cards
  ([`ef619a6`](https://github.com/chutch3/kenku/commit/ef619a60b53d783061f60628c744f63ad1ab4a4e))

- Show status badge, progress, and retry on library cards
  ([`5d5b6a3`](https://github.com/chutch3/kenku/commit/5d5b6a3175f832adf1efcd4fb348114c761e7b1b))

- Surface connector save failures as toasts via shared modal flow
  ([`9a87e13`](https://github.com/chutch3/kenku/commit/9a87e13e2abeaca61032fac79e085c508ef38594))

### Refactoring

- Decompose settings page into composable and per-card components
  ([`67ca481`](https://github.com/chutch3/kenku/commit/67ca4813ae58f4737abd56c23995538d51d3abf3))

- Extract job queue into composable and util with gated polling
  ([`2fd76aa`](https://github.com/chutch3/kenku/commit/2fd76aa083eb8aeb9804690d49740e1ee78916ad))

### Testing

- Cover duration formatting and the add-series flow
  ([`710b968`](https://github.com/chutch3/kenku/commit/710b968e17c7fe0909a1e32d1e727c8c7c1c5e28))


## v0.25.1 (2026-06-14)

### Bug Fixes

- Scope ComicHubFree chapter ids per series and fail sync on save errors
  ([`481af0f`](https://github.com/chutch3/kenku/commit/481af0f9cff0b8eeb77fea647c7004c3c2f1e197))


## v0.25.0 (2026-06-14)

### Features

- Self-heal wedged chapter syncs, stagger sync ticks, and log job failures
  ([`40b599f`](https://github.com/chutch3/kenku/commit/40b599ff3438d8028e2f3ee19cb3339aeb28d0df))


## v0.24.0 (2026-06-13)

### Bug Fixes

- /v2/Stats counts via EF across contexts instead of raw SQL with a wrong table name
  ([`8616fc4`](https://github.com/chutch3/kenku/commit/8616fc4c62020792530784b81d746c45512ad33b))

### Features

- Block adding a series with no chapters and offer a search for another source
  ([`cfa5cb7`](https://github.com/chutch3/kenku/commit/cfa5cb7d69c4461a33e434cf765c4614b9ae35d8))


## v0.23.0 (2026-06-13)

### Bug Fixes

- Discover manga section hides cleanly when genres are configured but all rails are empty
  ([`f1beca9`](https://github.com/chutch3/kenku/commit/f1beca9b1248b843895febb6145daa4345a8316f))

### Features

- Discover page rework — dedup rails, lead with fresh, lighter sections, external affordance
  ([`ddb895b`](https://github.com/chutch3/kenku/commit/ddb895bf6e7419b4197d8f9955956ce729e22aa0))


## v0.22.1 (2026-06-13)

### Bug Fixes

- Discovery genres are a constrained AniList multi-select instead of free text
  ([`b1be127`](https://github.com/chutch3/kenku/commit/b1be127370093725e34bcb349efa24b214163d14))

- Reddit feed user-agent set as raw header so the refresh job no longer fails
  ([`4dd652c`](https://github.com/chutch3/kenku/commit/4dd652c3df75816c830707043004656a86ca30cb))

### Refactoring

- Guard reddit client DI, self-heal wedged feed job, centralize user-agent setting
  ([`43ef985`](https://github.com/chutch3/kenku/commit/43ef985eb64ae4e3362e4a089e63508347be279e))


## v0.22.0 (2026-06-13)

### Bug Fixes

- Discovery genre auto-save reverts the chip and reports when the save fails
  ([`9274112`](https://github.com/chutch3/kenku/commit/92741121570ecee1864fde2815d10e2f1334df48))

- Discovery genres save on commit so half-typed entries are never dropped
  ([`3b5e3de`](https://github.com/chutch3/kenku/commit/3b5e3de1a72b3bcd8fd65bc80bf69672730ae9da))

- GetComics one-shot posts list as a single chapter instead of zero
  ([`5a02f58`](https://github.com/chutch3/kenku/commit/5a02f5849ca27fcfe89e96535bf81cb9a8867408))

### Continuous Integration

- Web checks run the component and browser e2e suites
  ([`cb917a5`](https://github.com/chutch3/kenku/commit/cb917a543a0fa10b1dd73ea27f68bcd8ac3a7d5e))

### Features

- Chapter download options endpoint and pinned downloads for multi-option posts
  ([`c5f69c4`](https://github.com/chutch3/kenku/commit/c5f69c424866eba88b36ba3693dc46f302d8a773))

- Discover page splits manga and comics sections with library-sized covers
  ([`9ff999f`](https://github.com/chutch3/kenku/commit/9ff999f0809e9b582b5f5c933678bf7a2a281635))

- Failed multi-option downloads offer a chooser in the activity queue
  ([`b09d91d`](https://github.com/chutch3/kenku/commit/b09d91dbf7233093e5cd7b7f0ccc12dd7561b46a))

- On-demand discovery feed refresh and a visible reason when the feed rail is empty
  ([`cbb15b5`](https://github.com/chutch3/kenku/commit/cbb15b54789007dd7e101581f2074cc725bd3ddb))

### Refactoring

- AddChapter takes a non-null number, dropping the dead numberless guard and re-parse
  ([`b3d5add`](https://github.com/chutch3/kenku/commit/b3d5add5fb44c73495df4dfe0bbf9ddd9b7a229d))

- Critique fixes for chooser resolve dedup, stale-options guard, and payload contract pin
  ([`dd98082`](https://github.com/chutch3/kenku/commit/dd9808248f7036a0b1b9c0a70c6cffcd82b96051))

### Testing

- Prove the discovery feed pipeline through the real container
  ([`4606561`](https://github.com/chutch3/kenku/commit/4606561647eb8334b935b9b6a01d30be0bfc135e))


## v0.21.0 (2026-06-12)

### Bug Fixes

- Stale discover resolution can no longer hijack the add modal for another card
  ([`1452747`](https://github.com/chutch3/kenku/commit/1452747aaa937138625f2f1c989a0c6921615c9c))

### Features

- Discover add modal opens instantly and resolves inside with search fallback
  ([`580155f`](https://github.com/chutch3/kenku/commit/580155fa041bec9c11a959c8ce823ee22144409f))

- Scope global search by content type and optionally skip torrent indexers
  ([`f30e8ee`](https://github.com/chutch3/kenku/commit/f30e8ee2a0fe0596b81c88b2c5711c536427dc3e))


## v0.20.0 (2026-06-12)

### Features

- Acquire back-catalogue issues via covering pack torrents with deduped pack tags
  ([`37abbf0`](https://github.com/chutch3/kenku/commit/37abbf0ff1f465955aa81c54d952425354f53c4a))

- Add series straight from discover via in-place modal with search fallback
  ([`7b21d89`](https://github.com/chutch3/kenku/commit/7b21d89ea82520117fbc013af122d7768dee90ca))

- Discover shelves for top rated, new this year, and configurable genre rails
  ([`bff8bb6`](https://github.com/chutch3/kenku/commit/bff8bb6f43ce66b627db89f125939c59d618a296))

- Fan a completed pack torrent out to every chapter its files cover
  ([`dcad666`](https://github.com/chutch3/kenku/commit/dcad666dce966e1acc8387eead1fbe2da1977ab0))

- Parse comic pack releases as issue ranges and expand them into issues
  ([`24808a2`](https://github.com/chutch3/kenku/commit/24808a20b5b2e515230022a8a52941ecf7cfaeb9))

- Reddit discovery rail backed by db cache refreshed hourly by a job
  ([`a750884`](https://github.com/chutch3/kenku/commit/a7508842bf56e098bd0f773766fdcd2652fad690))

- Torrents panel on the activity page with live progress and seeders
  ([`5e1e87b`](https://github.com/chutch3/kenku/commit/5e1e87bddba081acc46057aad7ae8f3006a703e6))

### Refactoring

- Critique fixes for discover empty state, stale docs, silent failures, and rail duplication
  ([`f4e59c5`](https://github.com/chutch3/kenku/commit/f4e59c526d87baef746444e2c607414eb4cbd9e2))


## v0.19.0 (2026-06-11)

### Features

- Comic series read as issues with no volume filter or layout select
  ([`a2f44fe`](https://github.com/chutch3/kenku/commit/a2f44fe210735d5d374ac82ba4caa94d637f04a4))

- Discover page with library-aware rails and one-click add through prefilled search
  ([`bbb60eb`](https://github.com/chutch3/kenku/commit/bbb60ebd074ebccd891409415fd7914248693f9c))

- Discovery rails API with AniList trending, fresh GetComics posts, and subreddit feeds
  ([`6149a68`](https://github.com/chutch3/kenku/commit/6149a684831359d2a35b33a260d5f0356a5cf137))


## v0.18.0 (2026-06-11)

### Bug Fixes

- Prefer the cached cover for tracked series so rotated source hosts cannot break covers
  ([`704be85`](https://github.com/chutch3/kenku/commit/704be85c3ded086c7db45d9a72d93ac634feea51))

- Re-resolve the series cover URL on chapter sync so rotated hosts heal
  ([`7f1af10`](https://github.com/chutch3/kenku/commit/7f1af10e18137e6246fe7b0c0a6bd6ba38c97db9))

- Report the stamped release version instead of empty git info in Docker builds
  ([`d842478`](https://github.com/chutch3/kenku/commit/d8424784e7deb0ce84d36a4d96ba50aea5b2c09e))

### Documentation

- Bring the READMEs up to date with comic sources, the job runtime, and current settings
  ([`73e278a`](https://github.com/chutch3/kenku/commit/73e278aa32591e7c3eae3bece61f69f620ad9f33))

### Features

- Explain layout behavior for comics in the layout select
  ([`a7a3200`](https://github.com/chutch3/kenku/commit/a7a3200b9488c33caaffbfcfbda57917444ae65e))

- Redesign series cards with a status-colored edge bar and a type-and-status info line
  ([`c2cb69d`](https://github.com/chutch3/kenku/commit/c2cb69de8f473c3fee61c07143c007617061f8bd))


## v0.17.0 (2026-06-11)

### Bug Fixes

- Hide manga volume assignment on comic series pages
  ([`0d0bffe`](https://github.com/chutch3/kenku/commit/0d0bffe8c5619dbf6c7a86b36ce0f4d377190dbb))

- Match connector names case-insensitively in the comic rule and torrent sweep, and pin the
  retention setting with a test
  ([`3e7bdef`](https://github.com/chutch3/kenku/commit/3e7bdef57e365bae5182497e75374acc8b1d3b48))

- Refresh series detail rollup and chapters, auto-refreshing when in-flight jobs drain
  ([`e64df86`](https://github.com/chutch3/kenku/commit/e64df86d89d05720494423e04e3e2a38dc333215))

- Skip MangaDex volume resolution for comic series
  ([`531b056`](https://github.com/chutch3/kenku/commit/531b056e0bcb3357d994c3dab147a0594356464a))

- Stop series delete from sweeping every chapter through the download client
  ([`2aaf7fc`](https://github.com/chutch3/kenku/commit/2aaf7fc8c2e3ceae12f963aeaa9dc3cd2465aa5f))

### Documentation

- Explain that library servers are rescan triggers, not metadata sync
  ([`e413c0c`](https://github.com/chutch3/kenku/commit/e413c0c6a0af9d63e07de2edd6087316d0971fbb))

### Features

- Badge comic series on cards and stop claiming indexer delivery for direct comic sources
  ([`411c7b3`](https://github.com/chutch3/kenku/commit/411c7b37e62c3c1064137944466f3ec84fb8729c))

- Configure job retention and download language from settings with full maintenance triggers
  ([`b527118`](https://github.com/chutch3/kenku/commit/b52711898a5b7315c4197dc2a2bf33c5fadce871))

- Confirm series deletion with in-flight feedback and a completion toast
  ([`b1f2e97`](https://github.com/chutch3/kenku/commit/b1f2e970f086b75ecf33238e178fc44ae951dd13))

- Enable or disable sources from settings
  ([`ae8a595`](https://github.com/chutch3/kenku/commit/ae8a595037ae310f59889a45556ae37b52d5e660))

- Expose the deployed version via the API and show it in the GUI
  ([`e790952`](https://github.com/chutch3/kenku/commit/e7909521eb58d1155393169fed9a69597f9f3620))

- Stable queue ordering with expandable job rows showing the full error
  ([`eb74163`](https://github.com/chutch3/kenku/commit/eb74163a9072b82c339993beb61df3f92208391c))

- Surface indexer rate-limit cooldowns in settings
  ([`cc84869`](https://github.com/chutch3/kenku/commit/cc848694ada1566e97b434860d4052a9384a5db8))

### Refactoring

- Surface delete failures, tick the cooldown badge, true queue footer counts, and registry-backed
  fetch keys
  ([`c72f700`](https://github.com/chutch3/kenku/commit/c72f7004d1e81c80845c31ff799cf50a2ac39148))


## v0.16.0 (2026-06-11)

### Continuous Integration

- Make version image builds reproducible from their tag and rerunnable on demand
  ([`eb33ce8`](https://github.com/chutch3/kenku/commit/eb33ce81538737bd1f28add0847463dafc9af27e))

### Features

- Add ComicHubFree as a page-reader comic source
  ([`f48e70a`](https://github.com/chutch3/kenku/commit/f48e70a948966868655343939ad11a96d4b4b937))

- Classify series as comics by source content type instead of acquisition kind
  ([`bf13f14`](https://github.com/chutch3/kenku/commit/bf13f14a145c27a977b8fb770e58a1d27ba63b0c))

- Discover GetComics series via tag archives and surface collection rows as chapters
  ([`c6ae823`](https://github.com/chutch3/kenku/commit/c6ae8236de9135acbdfdebd87b6c5a5f156c9d8b))

- Parse GetComics volume and collection titles into their series
  ([`3d3800b`](https://github.com/chutch3/kenku/commit/3d3800bc317663dcfc73db7c6bc6d75574c5cda9))


## v0.15.0 (2026-06-11)

### Bug Fixes

- End GetComics paging on a short page instead of probing into masked 404s
  ([`3318b3b`](https://github.com/chutch3/kenku/commit/3318b3bafb5efeb1d91870f45a467ab874ba9ad9))

### Features

- Add GetComics.org as a direct-archive comic source
  ([`67440f9`](https://github.com/chutch3/kenku/commit/67440f9f38ca11cdcd7638138f44ba00fffad897))

- Resolve GetComics posts to archive links at download time and park mirror-only posts for manual
  handling
  ([`03759a4`](https://github.com/chutch3/kenku/commit/03759a40a8bba84b284a19259ba5eade80f02ee5))

- Show direct-archive series as comics in the catalog
  ([`efc5c6e`](https://github.com/chutch3/kenku/commit/efc5c6e7503089c8931d349f3c67b88a2a2c5f4f))

### Testing

- Prove a GetComics direct-archive chapter downloads through the job runtime
  ([`47a9b35`](https://github.com/chutch3/kenku/commit/47a9b35a48ca18ba3184f5cda3e2cc4adc9ca54b))


## v0.14.0 (2026-06-10)

### Features

- Make the chapter-download retry budget configurable in download settings
  ([`2b79ee0`](https://github.com/chutch3/kenku/commit/2b79ee034e5726f94056db117a3b38985354947e))


## v0.13.2 (2026-06-10)

### Bug Fixes

- Move release-selection validation onto the record constructor params so the settings PATCH stops
  500ing
  ([`56fedd6`](https://github.com/chutch3/kenku/commit/56fedd6f5917ce9e439264481b688d862fedf1eb))


## v0.13.1 (2026-06-10)

### Bug Fixes

- Cool down a rate-limited indexer instead of researching it every chapter and burning the quota
  ([`ad5995a`](https://github.com/chutch3/kenku/commit/ad5995ab8fc6201459c68bb29b6b4e3b74b4e7e7))

- Read Metron credentials at request time so linking works without a restart
  ([`976e6c2`](https://github.com/chutch3/kenku/commit/976e6c23a04595274af426d08c44176191f49aea))

- Spare tracked series from the no-download cleanup so watchlist and paused series survive
  ([`2aecdd5`](https://github.com/chutch3/kenku/commit/2aecdd516824c121f78b6680e8bf7e75ca45f863))

- Sweep a deleted series jobs and tagged torrents so nothing retries against vanished rows
  ([`efb795a`](https://github.com/chutch3/kenku/commit/efb795a13886b7910bdd0b23bd8145480c26ef05))

### Chores

- Rename the backend test workflow to API Checks since it runs the full suite
  ([`04b92f6`](https://github.com/chutch3/kenku/commit/04b92f65bb0e13b333a28bcec1a5d34cef1996c5))

### Refactoring

- Collapse the repeated cover-and-sync enqueue blocks into one SeriesJobs helper
  ([`7e10ff7`](https://github.com/chutch3/kenku/commit/7e10ff70e2a78b15a77ae576162a10a11a81255a))

- Consolidate test fakes and image fixtures into shared FakeSeriesSource and TestImages
  ([`0ede957`](https://github.com/chutch3/kenku/commit/0ede957b34ebfb02c8d979bc823ce323e239b52a))

- Fold the eleven identical reconciler loops into one Reconciler base class
  ([`724ef7b`](https://github.com/chutch3/kenku/commit/724ef7bc25e7cd104fd46c71f0ccd2195e8abff7))

- Mirror schema field names on the SourceId DTO and map through From factories
  ([`8c1c5d7`](https://github.com/chutch3/kenku/commit/8c1c5d7b966ff5a895ac0a54ab7499a2b691abd2))

- Move the cover image pipeline off the SeriesSource base into CoverImageCache
  ([`81beb9b`](https://github.com/chutch3/kenku/commit/81beb9b2c40c8732c1f3b4738521a9c3dc80399a))

- Move the rollup aggregation and change-library workflow out of SeriesController into services
  ([`a5bda7e`](https://github.com/chutch3/kenku/commit/a5bda7ef8c9823e5b50588fef61d5984ef59ad49))

- Register each layer through extension methods and move boot work into StartupTasks
  ([`3b98e90`](https://github.com/chutch3/kenku/commit/3b98e9093cf208d7fb4debe4afcbd95cfe8911e9))

- Resolve domain services from the container instead of hand-constructing them in handlers
  ([`fe7c9b9`](https://github.com/chutch3/kenku/commit/fe7c9b968fd3d8202af031e43eb3a20749ee0b25))


## v0.13.0 (2026-06-09)

### Bug Fixes

- Coalesce duplicate enqueues onto NeedsAttention jobs so reconcilers stop spawning failed-job
  pileups
  ([`31a98fe`](https://github.com/chutch3/kenku/commit/31a98fe8e2a0088a062c3e272d679344cff64122))

- Make chapter-sync failures loud and strip the WeebCentral title slug that 404d chapter lists
  ([`60944fc`](https://github.com/chutch3/kenku/commit/60944fc690ecf7bc87ae3524562fdf71d3be4525))

- Treat torrent hand-off as deferred success so comic downloads stop failing and re-adding
  ([`6e339e5`](https://github.com/chutch3/kenku/commit/6e339e55b8cd66430c36e86ba97b9f2dbb16cd02))

### Features

- Acknowledge refresh actions with a brief toast so fast reloads are visible
  ([`4366575`](https://github.com/chutch3/kenku/commit/4366575daf9ec46a49e162c44897419f0a530e80))

- Add a per-series rollup so the library badge reflects real download state and failures
  ([`55d6c58`](https://github.com/chutch3/kenku/commit/55d6c58738e34399845b17f92dc8bc4385534211))

- Add Playwright golden-flow tests for the add modal and queue intervention
  ([`11a3a56`](https://github.com/chutch3/kenku/commit/11a3a56f54e7948429b9a52af5f41b9b6d2178f6))

- Add series from search via a modal with chapter preview and an add-only or add-and-download choice
  ([`5c8fb48`](https://github.com/chutch3/kenku/commit/5c8fb480a66aec31a14e74779167073e99bae0e8))

- Backfill missing covers from MyAnimeList and record why a cover refresh did nothing
  ([`be931ac`](https://github.com/chutch3/kenku/commit/be931ac8bea5c9b16fd8a21576b0da1612753566))

- Diverge the comic experience with source kinds, Metron covers for indexer series, and
  release-selection settings
  ([`ed1a494`](https://github.com/chutch3/kenku/commit/ed1a494fe44b445684445fe69e68a79aac3a9279))

- Turn the queue into a readable operations view with human job rows, contextual sync triggers, and
  source re-matching
  ([`53646f2`](https://github.com/chutch3/kenku/commit/53646f2eb92b7586514bc5147445527a2a16c0ee))


## v0.12.1 (2026-06-08)

### Bug Fixes

- Remove duplicate MetadataSourceController constructor that 500'd every endpoint
  ([`38cc244`](https://github.com/chutch3/kenku/commit/38cc244017f88a29d31895f9132354b2b6558fd6))

- Sync chapters immediately when a series is added so it is not left empty
  ([`420d2aa`](https://github.com/chutch3/kenku/commit/420d2aa391643592fe800f6a044f85c8d76f2df1))


## v0.12.0 (2026-06-08)

### Features

- Prune completed jobs after a retention window and bound the queue view
  ([`f683b51`](https://github.com/chutch3/kenku/commit/f683b51ca9928b39dbf8e70a1b08e4dcbbbc3e08))


## v0.11.0 (2026-06-08)

### Features

- Surface needs-attention jobs with dismiss and stop SendNotifications no-op churn
  ([`fd8d580`](https://github.com/chutch3/kenku/commit/fd8d5802441b48c3db65a95bb51cfff05414455e))


## v0.10.1 (2026-06-08)

### Bug Fixes

- Skip cover download for series with no cover URL to stop null-reference failures
  ([`80681d8`](https://github.com/chutch3/kenku/commit/80681d88acab6cbf5e228c75737fe97fef2700ef))


## v0.10.0 (2026-06-08)

### Features

- Show job run duration and timing in the queue view
  ([`9c16a3c`](https://github.com/chutch3/kenku/commit/9c16a3cd15f6a1aa4f93790c9f29bc29c5ef3d72))


## v0.9.3 (2026-06-08)

### Bug Fixes

- Reuse existing Author rows on metadata refresh to stop duplicate-key violations
  ([`e6bc970`](https://github.com/chutch3/kenku/commit/e6bc97027227737cb7922c0049a9dfedf519b66b))


## v0.9.2 (2026-06-08)

### Bug Fixes

- Default SeriesContext to split queries to stop cartesian-explosion timeouts
  ([`3056216`](https://github.com/chutch3/kenku/commit/30562160e9251354357c06306e5175eee9f55e44))


## v0.9.1 (2026-06-08)

### Bug Fixes

- Split MangaIncludeAll collection query to stop cartesian-explosion timeout
  ([`6cb81e1`](https://github.com/chutch3/kenku/commit/6cb81e1227604aec3a21bcbcbc2c60e10c2758c7))


## v0.9.0 (2026-06-07)

### Chores

- Remove rearch plan from gitignore
  ([`92e2427`](https://github.com/chutch3/kenku/commit/92e242751520a840c9559144b41c5bf42a5bf5d5))

- Stop tracking the rearch plan
  ([`a5c2028`](https://github.com/chutch3/kenku/commit/a5c202868ef2af4d83d609dba60d9483453ab92d))

### Features

- Migrate all background work to the job runtime
  ([`5ac33c2`](https://github.com/chutch3/kenku/commit/5ac33c2fb0cb7d0be79777030d60ee6432aeb078))


## v0.8.1 (2026-06-06)

### Bug Fixes

- Clarify the two metadata cards on series detail
  ([`3c29eb6`](https://github.com/chutch3/kenku/commit/3c29eb6fec7557319bcfa2b06b8559afc0e61b5d))

- Declutter source icons on series cards
  ([`92f6abd`](https://github.com/chutch3/kenku/commit/92f6abdc0c3758d1fc90de3c25e1dd80c9d8c7b1))

- Render primary elements in dark mode
  ([`e952642`](https://github.com/chutch3/kenku/commit/e9526424f0a75d24c9c329f0fd7bc95b8fb392cf))

### Documentation

- Add the release and deploy runbook
  ([`0fe312f`](https://github.com/chutch3/kenku/commit/0fe312f15d79edb39c2558ab9d80e1a897524d90))

- Capture activity and metadata concerns in the rearch plan
  ([`e52ce62`](https://github.com/chutch3/kenku/commit/e52ce62dec276b00ee1f8de8b28d2f8c13c6cd91))


## v0.8.0 (2026-06-05)

### Features

- Redesign the add-series search flow
  ([`ce4b3a5`](https://github.com/chutch3/kenku/commit/ce4b3a52600916e64e4d38174f227b7aea090677))

- Restructure settings into tabbed sections with status
  ([`c86094d`](https://github.com/chutch3/kenku/commit/c86094d05178e7fe838395be5de3f0ccc923feda))

- Streamline tracking with one-click add and clearer wording
  ([`d9aa84c`](https://github.com/chutch3/kenku/commit/d9aa84c8f9a074037da1ca976af6efb325ed1a41))

- Surface download progress and clearer source controls
  ([`0ffab48`](https://github.com/chutch3/kenku/commit/0ffab48a9ee118f7714e8d164286068a80fd57bd))


## v0.7.1 (2026-06-05)

### Bug Fixes

- Load page data on client-side navigation
  ([`6d8a76c`](https://github.com/chutch3/kenku/commit/6d8a76c623ba6f769ee93412a953cb0328717be7))

- Support enter-to-search and clarify source selection
  ([`4686bf0`](https://github.com/chutch3/kenku/commit/4686bf06686ebcfdccaee7c2921ea889d78dcf98))


## v0.7.0 (2026-06-05)

### Features

- Clarify series flow, surface status, and improve wayfinding
  ([`e8c9c05`](https://github.com/chutch3/kenku/commit/e8c9c0596e973ec389ffce67490ca026b8a43195))

- Reskin frontend with the karasu ink-and-vermillion theme
  ([`f8fd956`](https://github.com/chutch3/kenku/commit/f8fd956a500cec00f1f6092c8864f89f3214714c))


## v0.6.0 (2026-06-04)

### Bug Fixes

- Only capture entry-shaped tracker links, not generic site links
  ([`8e78043`](https://github.com/chutch3/kenku/commit/8e78043711268a2d409b0ece7e6cab2ee28677c1))

- Persist authoritative AniList id matches even without a volume aggregate
  ([`c5e9507`](https://github.com/chutch3/kenku/commit/c5e950703b4d0a8eb200d1c25f32d35d8ac84282))

- Tighten MangaUpdates link matching to entry urls
  ([`aed20ad`](https://github.com/chutch3/kenku/commit/aed20ad930b85fa197faa2992d7b8cae530028da))

### Features

- Backfill external tracker links onto existing series on re-import
  ([`8a6df18`](https://github.com/chutch3/kenku/commit/8a6df18d28243437061061789f2bd4d2550b195d))

- Capture external tracker links when parsing series pages
  ([`f2c1931`](https://github.com/chutch3/kenku/commit/f2c19311d4cde55c5f88054806841d153afd9b7f))

- Match volume source by AniList id and retire the blind title search
  ([`4dc1c49`](https://github.com/chutch3/kenku/commit/4dc1c49774a96f1c74c67ccbcd8339c549cf12ed))

### Refactoring

- Inject IHttpRequester into connectors instead of constructing it
  ([`8971fc7`](https://github.com/chutch3/kenku/commit/8971fc76015012678acf79bb37f7f96f98be3d31))

- Share an outside-in integration test base and fixtures
  ([`d0ec369`](https://github.com/chutch3/kenku/commit/d0ec3696fc35e88f5b6e0e39740f2c3a32710da5))

### Testing

- Add outside-in coverage for capture-to-match chain and link backfill
  ([`596b1c2`](https://github.com/chutch3/kenku/commit/596b1c226f0045471f9f914fe5e41fc31b90ae50))

- Cover connector link capture end-to-end through the add-series endpoint
  ([`bca9d5d`](https://github.com/chutch3/kenku/commit/bca9d5dfe13c7674c4d8dbdd38910980db695ff9))


## v0.5.0 (2026-06-04)

### Features

- Manual MangaDex link UI for series metadata
  ([`3fab14d`](https://github.com/chutch3/kenku/commit/3fab14d6130ce32efa308b3bb1f0a44c5ed952de))


## v0.4.3 (2026-06-04)

### Bug Fixes

- Resolve volumes for chapters before they download
  ([`2355500`](https://github.com/chutch3/kenku/commit/235550023460077842fae418acbc81af9ff1cdca))


## v0.4.2 (2026-06-04)

### Bug Fixes

- Prefer an indexer's own categories over the global comic filter
  ([`6964951`](https://github.com/chutch3/kenku/commit/69649511311c0bfa3a2604891e5a0b1d11ec86db))

### Testing

- Cover indexer search end-to-end across categories and failures
  ([`c681cd4`](https://github.com/chutch3/kenku/commit/c681cd43665bed1806c78ac0700074c4d72a914a))


## v0.4.1 (2026-06-03)

### Bug Fixes

- Send a User-Agent on MangaDex and Wikipedia requests
  ([`a26c116`](https://github.com/chutch3/kenku/commit/a26c116bd8e72059fa95d145b9770f89d146fc32))

### Testing

- Host the real app via WebApplicationFactory for true integration coverage
  ([`4448c03`](https://github.com/chutch3/kenku/commit/4448c031fdf21baec9a81ac2e56719c66e2cbde2))


## v0.4.0 (2026-06-03)

### Bug Fixes

- Honor manual volume lock during auto-match assignment
  ([`be0c2a3`](https://github.com/chutch3/kenku/commit/be0c2a3b7baee8892d702863b31199666d957015))

- Stop volume resolution rejecting valid MangaDex matches and fabricating oversized heuristic
  volumes
  ([`1a1a322`](https://github.com/chutch3/kenku/commit/1a1a3225ad3810f4407be44cf6ec5862066b2b86))

### Features

- Add Wikipedia chapter-list volume resolver
  ([`a1cc03e`](https://github.com/chutch3/kenku/commit/a1cc03ed6788e7f9fa695ad8fe1bc10c8d8063a0))

- Re-runnable multi-source volume resolution with manual lock
  ([`40333ed`](https://github.com/chutch3/kenku/commit/40333ede5a42650438985bb0ba031f47f2e49ae8))

- Rebuild bundled volumes when their chapter set changes
  ([`8ecf5de`](https://github.com/chutch3/kenku/commit/8ecf5decfbcc59da871c0d43a218427fc0fd04d7))

- Surface loose chapters with manual volume assignment in the UI
  ([`98def6c`](https://github.com/chutch3/kenku/commit/98def6caa74c2414fdaec67cc944692d56b5329a))

### Testing

- De-mock integration tests onto real units + WireMock, generalize naming
  ([`def4f7a`](https://github.com/chutch3/kenku/commit/def4f7a07a53ce9d9ccea792f5a7729be9ec2ae2))

- End-to-end pipeline integration test for merge, manual lock, self-heal
  ([`8166204`](https://github.com/chutch3/kenku/commit/8166204b3a8638b43aded2513fd333fc1398200c))

- End-to-end rebuild integration test with real zip I/O
  ([`f88c282`](https://github.com/chutch3/kenku/commit/f88c282d508197df6bd3a452a59ea1d0dc117621))

- Integration coverage for exact+heuristic composition and bloat-abort
  ([`7429b0d`](https://github.com/chutch3/kenku/commit/7429b0dc64f9eb993a60fdca9281c76ad27a2d52))

- Isolate Wikipedia nested-pipe test so an off-by-one count fails it
  ([`e7dea04`](https://github.com/chutch3/kenku/commit/e7dea0483e4045ddb007fc0360fbc2f7035713e0))

- Move controller and sync integration tests onto the harness and real queue
  ([`305dfc5`](https://github.com/chutch3/kenku/commit/305dfc54b1cdfda5f028059086755f1ab558601f))

- Pin frontend contract for loose-chapters volumes and assignment shapes
  ([`4abd35f`](https://github.com/chutch3/kenku/commit/4abd35f2d12ffdae15255ec9cc31a0a7ce774e8c))

- Rebuild ordering under the real WorkerQueue dependency scheduler
  ([`c6e1e36`](https://github.com/chutch3/kenku/commit/c6e1e36138bc77a46c17ecab082e4604b266eff9))

- VCR-style Dandadan integration test exercising real resolvers over captured HTTP
  ([`d35d013`](https://github.com/chutch3/kenku/commit/d35d0135a10a2dbdd73a32d0c3e94dfde15a995d))

- WireMock-based resolver integration with fault-injection cases
  ([`55058ed`](https://github.com/chutch3/kenku/commit/55058ed5ad277898b611a60ed11adb14bd52fb16))


## v0.3.2 (2026-06-03)

### Bug Fixes

- Place VolumeCBZ chapters flat instead of in volume folders
  ([`19c1968`](https://github.com/chutch3/kenku/commit/19c19683c9593bf4edcb4249754ffefb00b0a845))


## v0.3.1 (2026-06-03)

### Bug Fixes

- Treat bundled chapters as present so they are not re-downloaded
  ([`87d91c0`](https://github.com/chutch3/kenku/commit/87d91c02f78a527ed8b5b4e4921e4769d30e7f7b))


## v0.3.0 (2026-06-03)

### Bug Fixes

- Reconcile chapter files to the layout path after volume assignment
  ([`419255f`](https://github.com/chutch3/kenku/commit/419255f716deca868b0b72f898d5a5ccf57ebda2))

### Features

- Bundle ready volumes on a schedule, not only after a download
  ([`041dfa4`](https://github.com/chutch3/kenku/commit/041dfa41a5b9403830c0987fcb8c8a31700bb7d0))

### Refactoring

- Rename flow tests to integration tests
  ([`965309a`](https://github.com/chutch3/kenku/commit/965309a77b2234d5f6e8b48b033b6927cd917c40))


## v0.2.3 (2026-06-02)

### Bug Fixes

- Derive volume metadata on demand in the bundle endpoint
  ([`4429b9b`](https://github.com/chutch3/kenku/commit/4429b9b2d7ab6d10c2ab3ca0dd76eeb389ee38c9))


## v0.2.2 (2026-06-02)

### Bug Fixes

- Derive volume metadata from chapters when bundling instead of bailing
  ([`0b63598`](https://github.com/chutch3/kenku/commit/0b63598421c4ad65ff08417527784572071372c1))


## v0.2.1 (2026-06-02)

### Bug Fixes

- Load series sourceids in the chapter download worker query
  ([`227c903`](https://github.com/chutch3/kenku/commit/227c9032f6ebdbb670cf0e986e5a4e5b5c19bcf3))

### Testing

- Cover orphaned-file cleanup guard for untracked libraries
  ([`2af1693`](https://github.com/chutch3/kenku/commit/2af1693644c7f4eaffedce0e158ee707e20fdf11))

- Verify WeebCentral fetches the chapter images partial
  ([`6bc96f6`](https://github.com/chutch3/kenku/commit/6bc96f601d5ec544c773839d77110580b7d5d4ce))


## v0.2.0 (2026-06-02)

### Features

- Add library layout picker to the series download panel
  ([`bb35bb6`](https://github.com/chutch3/kenku/commit/bb35bb65e2df4dca427e60bbbbcec42223431200))

- Auto-bundle closed volumes under the VolumeCBZ layout
  ([`8a10214`](https://github.com/chutch3/kenku/commit/8a10214d69de19955dd609661745242bf1d9407b))

- Place downloaded chapters according to the series library layout
  ([`41e47d8`](https://github.com/chutch3/kenku/commit/41e47d83998e871fcb6b256de93bc02c0a4e1914))

- Surface per-volume bundle state and progress in the volumes API
  ([`4f909c8`](https://github.com/chutch3/kenku/commit/4f909c8bac8536240419a1efb63195dd3e41ab13))

### Refactoring

- Extract library layout path logic into LibraryLayoutResolver
  ([`0438043`](https://github.com/chutch3/kenku/commit/0438043b82fb978b2ed1371614395a69f8d4f1f1))


## v0.1.3 (2026-06-02)

### Bug Fixes

- Fetch WeebCentral chapter images from the images partial
  ([`d9cd2e9`](https://github.com/chutch3/kenku/commit/d9cd2e972dd87379b553dac59e09b366bfc6aec6))

- Prevent orphaned-file cleanup from deleting untracked libraries
  ([`0c79340`](https://github.com/chutch3/kenku/commit/0c79340d20951c43348970f1adf267b52960cd63))

- Skip writing an empty cbz when a chapter has no images
  ([`e4b7d1e`](https://github.com/chutch3/kenku/commit/e4b7d1e01c7de2241467483c327d1d8fb9315e32))


## v0.1.2 (2026-06-01)

### Bug Fixes

- Assign library to connector preview series via correct query param
  ([`ed23b37`](https://github.com/chutch3/kenku/commit/ed23b37c87d2953ac04144d7c5d188d396523962))

### Testing

- Guard frontend API calls against schema drift
  ([`7af1106`](https://github.com/chutch3/kenku/commit/7af110627aceae4395a39da022bb9414a15f084e))


## v0.1.1 (2026-06-01)

### Bug Fixes

- Load connector preview series detail from correct endpoint
  ([`26ebb40`](https://github.com/chutch3/kenku/commit/26ebb4040f35ce09ce951957663e69dc7b2b95c7))


## v0.1.0 (2026-06-01)

- Initial Release
