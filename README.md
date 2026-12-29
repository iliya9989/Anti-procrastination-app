# Focus Rocket

## TL;DR

- **What it is:** a Windows 11 app that keeps only your study material on the screen. While you study, a rocket flies: one minute is one point.
- **How it works:** pick a list of allowed apps and sites, choose a time, press Launch. If anything else opens, you have 20 seconds to put it away. Too late, and the flight is aborted: only 30% of its points stay.
- **Why come back:** the route goes from Earth to the edge of the visible Universe, with 67 achievements on the way. The whole of it takes a year at 3.5 hours a day.
- **Also inside:** Pomodoro, pauses, statistics, and an interface in English, Russian and Czech.
- **Your data stays on your computer.** No account, no ads, no subscription.
- **To start:** [install the app](#install), add its Chrome extension and fill your first list.

![The main screen on all thirteen scenes, from Earth and the Moon to a black hole and the edge of the visible Universe](docs/images/route.gif)

<sub>All pictures show the real app with made-up subjects and progress.</sub>

## How a flight goes

### 1. You launch

![Choosing 50 minutes, the check before liftoff, and the rocket takes off](docs/images/start.gif)

Choose a list and a length: 25, 50 or 90 minutes, your own from 10 minutes to 4 hours, or Pomodoro with up to 8 rounds. Before liftoff the app checks that everything is ready and offers to minimize whatever is not on the list. During the flight a small window with the timer stays in the corner.

### 2. Something distracts you

![A message opens Telegram, the countdown starts, and one click brings the notes back](docs/images/warning.gif)

If a forbidden window stays visible for more than two seconds, you hear a signal and a countdown begins. **Back to study**, or Ctrl + Alt + Backspace, minimizes everything forbidden. Nothing gets closed, so no work is lost.

The first countdown is 20 seconds, the next ones are 15, 10 and then 5. Every started hour has 60 seconds in reserve for distractions. When they run out, the flight is over.

### 3. You arrive

![Fifty minutes pass in seven seconds, the rocket reaches the Moon and two achievements open](docs/images/arrival.gif)

The timer here is sped up: 50 minutes in about 7 seconds. After an arrival the distance is yours for good. New places and achievements open, and everything the rocket has met stays on that screen.

## What's inside

### A list for every subject

![The Calculus list: allowed apps on the left, a tree of allowed and forbidden sites on the right](docs/images/lists.png)

Whatever is not on the list is forbidden during a flight.

- Allow a whole app, a whole site, one section of it or a single page.
- On YouTube, allow one channel, one playlist or one video. The home page, search and Shorts stay closed.
- The narrowest rule wins, so you can block a site and still open one page of it.
- The stop list starts with Telegram, Discord, Steam, Instagram, TikTok, Reddit, Netflix and Twitch. What is on it can't be allowed in the middle of a flight.

### A route through the Universe

![A black hole behind the rocket and the Andromeda Galaxy ahead](docs/images/andromeda.png)

There are 13 scenes, 19 places to reach and 57 meetings on the way, from Apollo 13 to a rover on Mars. The colours of the windows change with every scene.

Each scene keeps its own collection. Two arrows beside the title take you back through the scenes you have flown, but never ahead of the rocket: what comes next stays a surprise.

| Place | Study time from the start |
|---|---|
| Moon | 3.5 hours |
| Mars | 14 hours |
| Saturn | 52.5 hours |
| Proxima Centauri | 315 hours |
| Edge of the visible Universe | 1,277.5 hours |

### 67 achievements

![The achievements page scrolls by: some cards are earned, others are still shadows](docs/images/achievements.gif)

Of these, 19 come from places and 48 from the way you study: days in a row, flights without a single warning, Pomodoro rounds, hours on one subject. Each of the 48 brings its own object to the scene where you earned it, and the object tells you something true about itself.

### Statistics

![Last week: 12 hours 52 minutes of study by day and by list, and what distracted most](docs/images/statistics.png)

Hours by day and by list, completed and aborted flights, and what distracted you most.

## Strict, but fair

- **Pauses.** One of up to 5 minutes for every full 30 minutes, and at least one per flight. During a pause you can open anything. In Pomodoro there is one in every round, besides the 5-minute rests.
- **Sleep, crashes and restarts cost nothing.** The flight waits and goes on from the same place.
- **Studying from paper counts.** After 20 minutes without the mouse or the keyboard the app asks "Are you there?". If nobody answers, the timer waits.
- **You can make an exception.** "It's for study" allows a site or an app until the end of the flight, up to three times.
- **The first two flights are trial ones.** You see the warnings, but they can't abort the flight.

## Install

You need Windows 11 and, for studying in a browser, Chrome.

1. **Run `FocusRocketSetup-1.0.5.exe`.** It is one file and needs neither administrator rights nor the internet. The file itself is not kept in this repository, but you can [build it](#for-developers).
2. **If Windows says "Windows protected your PC",** press **More info**, then **Run anyway**. The app has no paid signature, so Windows doesn't know it.
3. **Add the Chrome extension.** The app shows how and copies the path for you. Without the extension it can't see your tabs, and Chrome is forbidden during a flight.
4. **Follow the short tour and fill your first list.** Open what you study with and press **Add the open site**, or paste a link.

## Good to know

- Tabs are visible only in Chrome. Any other browser is forbidden during a flight.
- The app can't see your phone, and you can always switch it off. It is a helper, not a lock.
- If Smart App Control is on, Windows won't run an app without a signature.
- It has been tested thoroughly, but so far on one laptop.
- A flight takes about 200 MB of memory and less than 1% of the processor.

## Your data

Lists, flights and points are kept in `%LOCALAPPDATA%\FocusRocket`, with copies for the last seven days. The journal of distractions holds only the names of apps and sites, never full addresses.

The extension tells the app which tabs are open only during a flight, at the check before it and when you add an open site. Only one question ever leaves the computer, and it goes to YouTube: who owns this video or playlist.

## For developers

The app is written in C# with .NET 10 and WPF and keeps its data in SQLite. A small Chrome extension talks to it over 127.0.0.1.

Unpack the .NET 10 SDK into `.tools/dotnet` (the version is in `global.json`), then run these in Git Bash:

| Command | What it does |
|---|---|
| `./dev.sh build` | Builds everything |
| `./aside.sh quick` | Checks the logic and every screen in all three languages, a minute or two |
| `./aside.sh` | All 736 checks, about 8 minutes. Needs Chrome, the internet and a built installer |
| `./setup.sh` | Packs the installer into `publish` |

### Project layout

| Folder | What is inside |
|---|---|
| `src/FocusRocket.Core` | Flights, list rules, the route, achievements and the texts in all languages. Knows nothing about Windows |
| `src/FocusRocket.App` | Windows and scenes, the watcher of open windows, the link with Chrome, the database, the watchdog |
| `src/extension` | The Chrome extension |
| `setup` | The installer: one small program with the whole app packed inside |
| `tests` | The checks and the tool that runs them on desktops nobody sees |
| `design` | Scripts that make the planet maps, the icons and a few letters the title font lacks |
