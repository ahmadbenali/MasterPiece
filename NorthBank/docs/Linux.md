
# CPU, load average & memory triage
### 1. `uptime` — Load Average at a Glance

Bash

```shell
$ uptime
 20:54:01 up 14 days,  3:22,  1 user,  load average: 4.50, 2.10, 1.05
```

- **The 3 numbers:** Exponentially decaying moving averages over **1, 5, and 15 minutes**. Read the trend from right to left (`1.05 → 2.10 → 4.50` means load is spiking; `4.50 → 2.10 → 1.05` means it is recovering).
    
- **What Linux actually counts:** Load average is **not** CPU percentage. On Linux, it is the average number of processes that are either:
    
    - **`R` (Runnable):** Actively running on a CPU or waiting in the run queue for CPU time.
        
    - **`D` (Uninterruptible Sleep):** Blocked waiting on I/O (usually slow disk or hung NFS).
        
- **How to judge if it's high:** Always compare it to your **CPU core count** (`nproc`). On a 4-core machine, a load of `4.0` means full utilization; on a 1-core machine, `4.0` means heavy saturation. If load is high _and_ CPU usage is low, you are usually looking at disk/I/O contention (`D` state processes).
    

### 2. `top` / `htop` — Who Is Eating the Resources?

Run `top` (always installed) or `htop` (easier to read visually). Focus on the CPU breakdown line (`%Cpu(s)`):

|**Field**|**Meaning**|**What a Spike Tells You**|
|---|---|---|
|**`us` (user)**|Normal application code|Your app, JVM, Python worker, etc., is busy.|
|**`sy` (system)**|Linux kernel work|Heavy syscalls, context switching, network/file operations.|
|**`wa` (iowait)**|CPU idle waiting for disk/I/O|Disk bottleneck or slow storage (not a CPU compute issue).|
|**`id` (idle)**|Doing nothing|Healthy headroom if high.|
|**`st` (steal)**|Hypervisor took CPU time|Noisy neighbor on a cloud VM (e.g., GCP/AWS).|

- **Useful `top` shortcuts:**
    
    - Press `1` to expand individual CPU cores (spots single-threaded bottlenecks where one core is at 100%).
        
    - Press `P` to sort by **CPU %**, `M` to sort by **Memory %**.
        
    - Check the `S` (state) column for lots of `D` (disk-blocked) or `Z` (zombie) processes.
        

### 3. `vmstat 1` — Live Stream of CPU, Memory, Swap & I/O

Running `vmstat 1` prints system stats every 1 second. **Always ignore the very first line**, because it is a cumulative average since boot; watch lines 2 onward.

Bash

```shell
$ vmstat 1
procs -----------memory---------- ---swap-- -----io---- -system-- ------cpu-----
 r  b   swpd   free   buff  cache   si   so    bi    bo   in   cs us sy id wa st
 5  0      0 120400  45000 890000    0    0    12    40  850 1200 78  8 14  0  0
```

- **`procs`:**
    
    - `r` (runnable): Processes waiting for CPU. If `r` is consistently higher than `nproc`, you are **CPU-bound**.
        
    - `b` (blocked): Processes stuck in uninterruptible sleep (`D`). If `b > 0`, suspect **disk/I/O saturation**.
        
- **`swap` (`si` / `so`):**
    
    - `si` (swap in) and `so` (swap out) measure KB/s moving between RAM and disk.
        
    - Having _some_ used swap (`swpd > 0`) can be fine if old idle pages were pushed out. Seeing **active non-zero `si` and `so`** under load means the server is **thrashing** (constantly hitting slow disk instead of RAM).
        
- **`io` (`bi` / `bo`):** Blocks read in / written out per second. High `bi`/`bo` + high `wa` confirms a disk bottleneck.
    
- **`system` (`cs`):** Context switches per second. Very high `cs` alongside high `sy` means too many threads/processes fighting for CPU time.
    

### 4. `free -h` — `used` vs. `buff/cache` vs. `available`

Bash

```shell
$ free -h
               total        used        free      shared  buff/cache   available
Mem:            15Gi       6.2Gi       1.1Gi       300Mi       8.2Gi       8.9Gi
Swap:          2.0Gi       0.0Ki       2.0Gi
```

The classic beginner trap is panicking because `free` is low (`1.1Gi`). Linux follows the rule **"unused RAM is wasted RAM"**—it uses spare memory to cache files read from disk.

- **`used`:** Memory actively consumed by running processes (and non-reclaimable kernel slabs).
    
- **`buff/cache`:** Page cache (file contents) and buffers (filesystem metadata). The kernel can **immediately drop or reclaim** most of this if an application needs RAM.
    
- **`available`:** The **single most important number** to check. It estimates how much memory is actually available for starting new processes _without_ swapping (`free` + reclaimable `buff/cache`).
    

### 5. OOM Killer (`dmesg | grep -i oom`)

When **both** physical RAM and swap (if enabled) are exhausted, the Linux kernel invokes the **Out-Of-Memory (OOM) Killer** to free memory immediately instead of freezing the entire OS.

Bash

```shell
$ dmesg -T | grep -i -E "oom|killed process"
[Wed Dec 16 20:51:12 2026] Out of memory: Killed process 18423 (java) total-vm:4128900kB, anon-rss:3145728kB, file-rss:0kB, shmem-rss:0kB, UID:1001 pgtables:6280kB oom_score_adj:0
```

- **Use `-T` with `dmesg`** to get human-readable timestamps (correlating the kill time with an alert or traffic spike).
    
- **How it chooses a victim:** The kernel computes an `oom_score` based mainly on how much memory a process uses relative to total RAM, adjusted by `oom_score_adj` (range `-1000` to `1000`). Setting `-1000` (often used for `sshd`) protects a process from being killed.
    
- **Key fields to read:**
    
    - `Killed process <PID> (<name>)` tells you which service died.
        
    - `anon-rss` is the actual physical RAM that process was holding (usually the culprit—or a victim alongside a memory leak).
        
- **Inside Docker/Kubernetes:** A container hitting its cgroup memory limit triggers a container-scoped OOM kill even if the host still has free RAM (in Kubernetes, you'll see `OOMKilled`, exit code `137`).

# Disk, filesystems, inodes & open deleted files
### 1. `df -h` vs. `df -i` — Space vs. Inode Exhaustion

Every file and directory on a standard Linux filesystem (like ext4 or XFS) needs two things: **data blocks** (for its contents) and an **inode** (for its metadata: permissions, owner, timestamps, and pointers to the data blocks—everything _except_ the filename).

Bash

```shell
$ df -h
Filesystem      Size  Used Avail Use% Mounted on
/dev/sda1        50G   49G   1.0G  98% /

$ df -i
Filesystem      Inodes   IUsed   IFree IUse% Mounted on
/dev/sda1      3276800 3276800       0  100% /
```

- **`df -h` (human-readable blocks):** Shows how much actual disk capacity is used.
    
- **`df -i` (inodes):** Shows how many files/directories you can still create.
    
- **The classic interview trap:** An app throws `No space left on device`, you run `df -h`, and it shows only **20% used**. You then run `df -i` and see **100% `IUse%`**. That means millions of tiny files (e.g., session files, cache files, mail spools, or unrotated logs) exhausted all available inodes.
    
- **How to find the culprit directory:**
    
    Bash
    
    ```shell
    # Count files per subdirectory in /var
    find /var -xdev -printf '%h\n' | sort | uniq -c | sort -k 1 -n | tail -n 10
    ```
    
    _(Note: `-xdev` prevents crossing into other mounted filesystems like `/proc` or `/sys`.)_
    

### 2. `du -sh` — Finding What Is Actually Taking Space

`df` reads filesystem **metadata** directly from the superblock (instant). `du` (disk usage) **walks the directory tree** and sums the size of every file it finds (slower on huge directories).

Bash

```shell
# Check top-level directories under root without crossing filesystems
sudo du -xhd 1 / | sort -hr
```

- `-x`: Stay on the same filesystem (skip virtual filesystems or separate mounts).
    
- `-h`: Human-readable (`K`, `M`, `G`).
    
- `-d 1` (or `--max-depth=1`): Only show immediate subdirectories instead of flooding your terminal with every nested file.
    
- `sort -hr`: Sort human-readable sizes from largest to smallest.
    

**Classic `df` vs. `du` mismatch:** If `df -h` reports `49G Used` on `/`, but `du -xhd 1 /` only adds up to `12G`, there is a **37G ghost**. That almost always means **deleted files still held open by a process** (see Section 5 below) or **files hidden underneath a mount point**.

### 3. `lsof +L1` — Open Deleted Files ("Ghost" Disk Usage)

In Linux, deleting a file (`rm app.log`) only removes its directory entry (unlinks it). As long as a running process still holds an open **file descriptor** to that inode, the kernel keeps the data blocks allocated on disk until the process closes the file or exits.

Bash

```shell
$ sudo lsof +L1
COMMAND   PID  USER   FD   TYPE DEVICE    SIZE/OFF NLINK   NODE NAME
java    14820  app     4w   REG    8,1 38452901888     0 918274 /var/log/app.log (deleted)
```

- **`+L1`:** Lists open files whose **link count** (`NLINK`) is less than `1` (i.e., `0`, meaning unlinked/deleted).
    
- **How to fix it safely:**
    
    - **Cleanest way:** Restart the process (`PID 14820`, e.g., `systemctl restart myapp`) so it closes the file descriptor and the kernel immediately frees the 38 GB.
        
    - **Without restarting (if you can't afford downtime):** Truncate the file descriptor directly via `/proc`:
        
        Bash
        
        ```shell
        sudo truncate -s 0 /proc/14820/fd/4
        ```
        
        _(Here `14820` is the PID and `4` is the numeric FD from `4w`.)_
        

### 4. Mounting, `mount`, and `/etc/fstab`

A disk partition isn't usable until it's attached (**mounted**) to a directory (a mount point) in the single Linux directory tree.

- **Inspect current mounts:**
    
    Bash
    
    ```shell
    mount | column -t     # or: findmnt  (cleaner tree view)
    lsblk -f              # lists block devices, filesystems, UUIDs, and mount points
    ```
    
- **Mount / unmount manually:**
    
    Bash
    
    ```shell
    sudo mount /dev/sdb1 /mnt/data
    sudo umount /mnt/data
    ```
    
- **Persistent mounts:** Configured in `/etc/fstab` (always prefer **UUID** from `blkid` or `lsblk -f` over `/dev/sdb1`, because device letters can change across reboots).
    
- **Hidden-files-under-mount trap:** If you write 20 GB into `/mnt/data` _before_ mounting a disk there, and then mount `/dev/sdb1` on top of `/mnt/data`, those 20 GB disappear from `du` while still consuming space on `/` in `df`.
    
- **`umount: target is busy`:** A process is using a file or has its working directory inside the mount point. Find it with `lsof +f -- /mnt/data` or `fuser -vm /mnt/data`.
    

### 5. `iostat` — Measuring Disk I/O Bottlenecks

Part of the `sysstat` package, `iostat` shows whether your disk subsystem is actually saturated (useful when `vmstat 1` shows high `wa` / `b`).

Bash

```shell
$ iostat -xz 1
Device  r/s   w/s   rkB/s   wkB/s  r_await  w_await  aqu-sz  %util
sda    45.0 180.0  1200.0  9400.0     1.20    28.50    6.40  98.20
```

- **`-x`:** Extended stats.
    
- **`-z`:** Omit idle devices with zero activity.
    
- **`1`:** Print every 1 second (as with `vmstat 1`, **ignore the first block**—it's the average since boot).
    
- **Key columns to read:**
    
    - **`r_await` / `w_await`:** Average time (in ms) for read/write requests to complete (including queue wait). Under ~5 ms is typical for SSDs; sustained spikes into tens or hundreds of ms mean storage latency is hurting your app.
        
    - **`aqu-sz`:** Average queue length. A growing queue means requests are arriving faster than the disk can serve them.
        
    - **`%util`:** Percentage of time the device had at least one active request. Near `100%` signals saturation on single-queue disks (note: modern NVMe/RAID/cloud SSDs can handle parallel I/O, so watch `await` alongside `%util`).
# Processes, signals & systemd services
### 1. `ps aux` — Snapshotting Running Processes

`ps aux` lists every running process on the system at that exact instant (unlike `top`, it does not auto-refresh).

Bash

```shell
$ ps aux | grep nginx
USER       PID %CPU %MEM    VSZ   RSS TTY      STAT START   TIME COMMAND
root      1024  0.0  0.1  55420  9400 ?        Ss   Dec14   0:02 nginx: master process
www-data  1025  1.2  0.4  58900 32100 ?        S    Dec14   4:18 nginx: worker process
```

- **`VSZ` vs. `RSS`:**
    
    - `VSZ` (Virtual Set Size) is all virtual memory mapped by the process (includes shared libraries, swapped pages, and reserved-but-unused space).
        
    - `RSS` (Resident Set Size) is the actual **physical RAM** the process is currently holding. Use `RSS` when hunting memory leaks.
        
- **`STAT` (Process State Codes):**
    
    - `R`: Running or runnable (on CPU or waiting in the run queue).
        
    - `S`: Interruptible sleep (waiting for an event, like network input).
        
    - `D`: Uninterruptible sleep (stuck waiting on I/O, usually disk or hung NFS—cannot be killed by signals until I/O completes).
        
    - `T`: Stopped (paused by `SIGSTOP` / Ctrl+Z or a debugger).
        
    - `Z`: **Zombie** (terminated, waiting for its parent to reap its exit code).
        
    - _Extra flags:_ `s` = session leader, `+` = in the foreground process group, `l` = multi-threaded.
        
- **Quick sorting/filtering:**
    
    Bash
    
    ```shell
    ps aux --sort=-%mem | head -n 10    # Top 10 RAM consumers
    ps -ef --forest                     # Tree view showing parent-child hierarchy (PPID)
    ```
    

### 2. `SIGTERM` vs. `SIGKILL` — Graceful vs. Forced Shutdown

Signals are software interrupts sent to a process via `kill` (e.g., `kill -15 <PID>` or `kill -9 <PID>`). Note that `kill <PID>` sends **`SIGTERM` (15)** by default.

|**Signal**|**Number**|**Behavior**|**When to Use**|
|---|---|---|---|
|**`SIGHUP`**|`1`|Hangup—many daemons (like Nginx) catch it to **reload config** without dropping connections|Applying config changes zero-downtime|
|**`SIGINT`**|`2`|Interrupt (same as `Ctrl+C` in terminal)|Stopping interactive CLI jobs|
|**`SIGTERM`**|`15`|**Graceful stop.** The process can catch it, finish in-flight requests, flush buffers, close DB connections, and remove lock/PID files|**Always try this first**|
|**`SIGKILL`**|`9`|**Immediate kernel kill.** Cannot be caught, blocked, or ignored|Last resort when `SIGTERM` hangs (risks corrupting files or leaving orphaned temp files)|

- **Why `SIGKILL` doesn't kill everything:** If a process is in **`D` (uninterruptible sleep)** waiting on dead disk/NFS hardware, even `kill -9` waits in queue until the kernel syscall returns.
    

### 3. Zombie vs. Orphan Processes

This is a classic Linux interview question because both involve parent-child lifecycle bugs, yet they are completely different:

|**Feature**|**Zombie Process (Z / <defunct>)**|**Orphan Process**|
|---|---|---|
|**What happened?**|The **child died**, but the parent has **not yet called `wait()`** to read its exit status|The **parent died** while the child is still running|
|**Resource usage**|Uses **zero** CPU and RAM—only holds a single entry in the kernel's **process table (PID)**|Uses normal CPU/RAM like any running process|
|**Who adopts it?**|Still attached to its living parent|Immediately adopted by PID 1 (`systemd` / `init`), which reaps it cleanly when it eventually finishes|
|**Why is it dangerous?**|Thousands of zombies can exhaust the system's PID limit (`pid_max`), preventing new processes from starting|Usually harmless (daemons actually do this intentionally), unless it's a runaway worker leaking memory|
|**How to clear it?**|**You cannot `kill -9` a zombie** (it's already dead). You must send a signal (like `SIGCHLD`) to its **parent (`PPID`)**, or restart/kill the parent so PID 1 adopts and reaps the zombie|Find its PID and stop it normally with `SIGTERM` if it shouldn't be running|

- **Finding zombies and their parents:**
    
    Bash
    
    ```shell
    ps -eo pid,ppid,stat,comm | awk '$3 ~ /^Z/'
    ```
    

### 4. `systemctl` — Managing Services & Units

`systemd` (PID 1) starts, monitors, restarts, and isolates services (called **units**, e.g., `nginx.service`, `docker.service`).

- **Core lifecycle commands:**
    
    Bash
    
    ```shell
    sudo systemctl status nginx          # Active state, PID, memory, and recent log lines
    sudo systemctl start|stop nginx      # Start or stop now
    sudo systemctl restart nginx         # Full stop + start (drops connections briefly)
    sudo systemctl reload nginx          # Send reload signal (SIGHUP) without dropping connections
    sudo systemctl enable --now nginx    # Start immediately AND enable on boot
    sudo systemctl disable nginx         # Prevent starting on boot
    ```
    
- **Triage commands when a box boots broken:**
    
    Bash
    
    ```shell
    systemctl --failed                   # Show all services currently in a failed state
    systemctl list-units --type=service --state=running
    sudo systemctl daemon-reload         # Required after editing any .service unit file
    ```
    
- **Reading a `status` failure:** Look at the `Active:` line:
    
    - `active (running)` → Healthy.
        
    - `activating (auto-restart)` → Crash-looping (check `journalctl`).
        
    - `failed (Result: exit-code)` → App returned a non-zero exit code (config typo, missing file, port already in use).
        
    - `failed (Result: oom-kill)` → Killed by the OOM killer.
        

### 5. `journalctl -u` — Inspecting Service Logs

`journald` collects structured logs from `systemd` services and the kernel.

Bash

```shell
# All logs for a specific service
sudo journalctl -u nginx.service

# Follow live logs (like tail -f)
sudo journalctl -u nginx -f

# Only errors from the current boot, most recent at the bottom
sudo journalctl -u nginx -b -p err -e

# Narrow down to a specific outage window
sudo journalctl -u nginx --since "2026-12-17 12:00:00" --until "2026-12-17 12:30:00"
```

- **Useful flags to remember:**
    
    - `-u <unit>`: Filter by service unit.
        
    - `-f`: Follow new log lines live.
        
    - `-b`: Current boot only (`-b -1` for the previous boot—critical after an unexpected crash/reboot).
        
    - `-p err`: Filter by priority (`emerg`, `alert`, `crit`, `err`, `warning`, `info`, `debug`).
        
    - `-n 50`: Show only the last 50 lines.
        
    - `--no-pager`: Print raw output without opening `less` (helpful when piping to `grep`).

# Users, permissions & SSH basics
### 1. Reading Permissions, `chmod`, and `chown`

Every file and directory has three permission classes: **User (`u`/owner)**, **Group (`g`)**, and **Others (`o`)**. When you run `ls -la`, look at the 10-character mode string:

Plaintext

```
-rwxr-x--- 1 deploy www-data 4096 Dec 17 10:00 app.sh
│└┬┘└┬┘└┬┘   │      │
│ │  │  │    owner  group
│ │  │  └── others: --- (0)
│ │  └───── group:  r-x (5)
│ └──────── owner:  rwx (7)
└────────── file type (- = file, d = directory, l = symlink)
```

- **Numeric (octal) values:** `r` (read) = `4`, `w` (write) = `2`, `x` (execute) = `1`. Add them up per class:
    
    - `644` (`rw-r--r--`): Standard for regular files and configs.
        
    - `755` (`rwxr-xr-x`): Standard for scripts, binaries, and directories.
        
    - `600` (`rw-------`): Private files (SSH private keys, secrets).
        
    - `700` (`rwx------`): Private directories (like `~/.ssh`).
        
- **Crucial directory difference:** On a **directory**, `r` lets you list filenames (`ls`), `w` lets you create/delete files inside it (even if you don't own those files!), and `x` (traverse) lets you `cd` into it or access a file inside if you know its exact name. Without `+x` on every parent directory in the path, you cannot reach a file even if the file itself is `777`.
    
- **Common commands:**
    
    Bash
    
    ```shell
    chmod 640 /etc/app/config.yaml        # Set exact numeric permissions
    chmod u+x,o-r script.sh               # Symbolic: add execute for owner, remove read for others
    sudo chown deploy:www-data app.sh     # Change owner and group
    sudo chown -R deploy:deploy /opt/app  # Apply recursively to directory and contents
    ```
    

### 2. Special Permission Bits: SUID, SGID, and Sticky Bit

Beyond standard `rwx`, Linux has three special bits that show up as a fourth leading octal digit (or as `s`/`t` in `ls -l`):

|**Bit**|**Octal**|**Letter**|**On a File**|**On a Directory**|**Classic Example**|
|---|---|---|---|---|---|
|**SUID** (Set User ID)|`4xxx`|`s` (in owner `x`)|Runs with the **file owner's** privileges instead of the caller's|Ignored on Linux|`/usr/bin/passwd` (`-rwsr-xr-x` root) lets regular users edit `/etc/shadow`|
|**SGID** (Set Group ID)|`2xxx`|`s` (in group `x`)|Runs with the **file group's** privileges|New files created inside **inherit the directory's group**|Shared team folder `/srv/team` so everyone's files stay group-owned|
|**Sticky Bit**|`1xxx`|`t` (in others `x`)|Ignored on modern Linux|Only the **file owner, directory owner, or root** can delete/rename files inside|`/tmp` (`drwxrwxrwt`) so users can't delete each other's temp files|

_(If you see a capital `S` or `T` in `ls -l`, it means the special bit is set, **but the underlying `x` execute bit is missing**—for example, `chmod 4644` instead of `4755`.)_

Bash

```shell
chmod 2775 /srv/shared    # SGID on a shared directory
chmod 1777 /tmp           # Sticky bit on a world-writable directory
```

### 3. Troubleshooting SSH Key & Authentication Issues

When `ssh user@host` fails with `Permission denied (publickey)`, don't guess. Follow a strict client-to-server check:

1. **Run SSH with verbose output (`-vvv`):**
    
    Bash
    
    ```shell
    ssh -vvv -i ~/.ssh/id_ed25519 user@server_ip
    ```
    
    Look for which key it actually offers (`Offering public key:`), whether the server accepts or ignores it, and whether it falls back to another auth method or hits `Too many authentication failures`.
    
2. **Check local client permissions:** OpenSSH refuses to use a private key if other users can read it (it prints `UNPROTECTED PRIVATE KEY FILE!`).
    
    Bash
    
    ```shell
    chmod 700 ~/.ssh
    chmod 600 ~/.ssh/id_ed25519
    chmod 644 ~/.ssh/id_ed25519.pub
    ```
    
3. **Check remote server permissions & ownership:** This is the #1 reason key auth fails silently when `StrictModes yes` (the default) is active in `sshd_config`. On the server:
    
    Bash
    
    ```shell
    chmod 755 ~                        # Home dir must NOT be group/world writable
    chmod 700 ~/.ssh
    chmod 600 ~/.ssh/authorized_keys
    chown -R user:user ~/.ssh
    ```
    
    _(If `~`, `~/.ssh`, or `authorized_keys` is owned by the wrong user or writable by group/others, `sshd` silently rejects the key.)_
    
4. **Verify the key content & daemon config:**
    
    - Confirm the exact public key line from `~/.ssh/id_ed25519.pub` is pasted onto a single line in the server's `~/.ssh/authorized_keys` without line breaks or trailing junk.
        
    - Check `/etc/ssh/sshd_config` for:
        
        - `PubkeyAuthentication yes`
            
        - `PermitRootLogin no` / `prohibit-password` (if trying to SSH as `root`)
            
        - `AllowUsers` / `AllowGroups` (make sure your user isn't excluded)
            
5. **Read the server-side auth log:** If you have console/another session access, the server tells you the _exact_ reason it rejected the key:
    
    Bash
    
    ```shell
    sudo tail -n 30 /var/log/auth.log          # Debian/Ubuntu
    # or on systemd systems:
    sudo journalctl -u ssh -n 30 --no-pager    # sshd on RHEL/CentOS
    ```
    
    You'll immediately see messages like `Authentication refused: bad ownership or modes for directory /home/user/.ssh` or `User alice not allowed because not listed in AllowUsers`.

# Linux kernel namespaces & cgroups (concepts)
A container is not a mini virtual machine—it has no separate kernel. It is just a normal Linux process running on the host kernel, wrapped in two kernel features:

- **Namespaces** control **what the process can see** (isolation).
    
- **cgroups (Control Groups)** control **how much the process can use** (resource limits).
    

### 1. Namespaces: What a Container Can See

Normally, all processes share one global view of the system (one process list, one network stack, one filesystem, one hostname). When Docker starts a container, it calls the kernel (via `clone()` / `unshare()`) to give that process its own private list for each namespace.

|**Namespace**|**What It Isolates**|**Inside the Container**|**On the Host**|
|---|---|---|---|
|**PID**|Process IDs|Your app sees itself as **PID 1** and only sees other processes in the same container.|The kernel still tracks it with a normal host PID (e.g., `PID 14820`). Running `ps aux` on the host reveals the container process.|
|**Network (`net`)**|Network interfaces, IPs, ports, routing tables, firewall rules|Gets its own virtual Ethernet interface (`eth0`), its own IP address, and its own port space (so two containers can both bind to port `80` without colliding).|Usually connects via a **`veth` pair** (virtual cable) plugged into a host bridge like `docker0`.|
|**Mount (`mnt`)**|Filesystem mount points|Sees the container image's root filesystem (`/`, `/etc`, `/var`) as its entire disk. It cannot browse the host's `/` unless you explicitly bind-mount a folder in.|Mounted under a host directory (e.g., `/var/lib/docker/overlay2/...`).|
|**UTS**|Hostname & NIS domain name|Gets its own hostname (usually the container ID by default) when running `hostname`.|Host keeps its original hostname untouched.|

_(Two other namespaces you'll occasionally hear about: **IPC** isolates inter-process communication like shared memory, and **User** maps UID `0` (root) inside the container to an unprivileged UID on the host for security.)_

**Interview tie-in:** When you run `docker exec -it <container> bash`, Docker does not start a second VM—it starts a `bash` process on the host and uses the **`setns()`** syscall to join the running container's existing namespaces.

### 2. cgroups: How Much a Container Can Use

Even if a container _thinks_ it is alone on the machine (thanks to namespaces), without limits a single runaway process could eat 100% of the host's RAM or CPU and crash everything else. **cgroups** group processes together and enforce strict hardware quotas via the kernel scheduler and memory manager.

- **CPU limits (e.g., `docker run --cpus="1.5"`):**
    
    - Controlled by the kernel's **Completely Fair Scheduler (CFS)** quota/period mechanism.
        
    - When a container tries to use more CPU than its quota, it is **throttled** (paused until the next scheduling window)—it is **not** killed.
        
    - _Symptom in prod:_ Latency spikes and high CPU throttling metrics, even if the host still has idle cores.
        
- **Memory limits (e.g., `docker run -m 512m`):**
    
    - Unlike CPU, memory is **incompressible**—the kernel cannot just "slow down" RAM allocation.
        
    - If a container crosses its cgroup memory limit, the kernel triggers a **cgroup-scoped OOM Kill** against a process inside that container (in Docker/Kubernetes, this shows up as `OOMKilled` with exit code **`137`**).
        
- **PIDs & I/O limits:**
    
    - cgroups can also cap the maximum number of processes (`--pids-limit`) to stop fork bombs, and limit disk read/write bandwidth (IOPS / MB/s).
        

### 3. Why SREs Need to Understand This (The Practical Payoff)

1. **`free -h` / `top` inside a container can lie:** Older tools read host-level `/proc/meminfo` or `/proc/cpuinfo`, showing the _host's_ 64 GB RAM even if the container's cgroup limit is 512 MB. (Always verify actual limits via `/sys/fs/cgroup/` or `docker stats` / `kubectl describe pod`.)
    
2. **Debugging from the host:** Because containers are just host processes, you can inspect a stripped-down container (with no `tcpdump` or `ss` installed) directly from the host by entering its namespace with **`nsenter`**:
    
    Bash
    
    ```shell
    sudo nsenter -t <host_pid> -n ss -tlnp
    ```
    
    _(Here `-t` targets the container's host PID and `-n` enters its network namespace.)_
    

**One-liner to nail it in an interview:**

> "Containers aren't lightweight VMs—they're regular Linux processes isolated from seeing the host using **namespaces** (PID, net, mnt, UTS, IPC, user) and restricted from hogging host resources using **cgroups** (CPU throttling, memory OOM limits, I/O, and PID caps)."