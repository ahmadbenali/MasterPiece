> [!Question]
> A SYN reaches the machine `10.0.1.5`, and the kernel accepts it. But **no process is listening** on port `8080` at that address. What does the client see?
> 
> ASN: An immediate _connection refused_, because the kernel replies with an RST

==🔴The SYN **did reach** the machine==, and that machine's kernel is working. The kernel looks up port 8080 on `10.0.1.5`, finds nothing listening, and **answers right away** with an ==🔴**RST**== ("reset: nobody is at this door"). The client gets that reply about one round-trip later and reports `connection refused`.

==🔴A timeout== needs the opposite: **no reply at all**. The client sends the SYN, hears nothing, retries a few times, and gives up after many seconds. Nothing replies only when the SYN never reached a kernel that could answer, because something along the path threw it away.

**A SYN gets exactly one of three outcomes:**

|Client sees|What came back|What it proves|
|---|---|---|
|Connected|SYN-ACK|A process is listening on that `IP:port`|
|**Refused** (instant)|RST|The packet **reached the host**, but nothing listens on that `IP:port`|
|**Timeout** (slow)|nothing|The packet was **dropped somewhere** (firewall, bad route, host down)|

> [!NOTE]
> So the speed of the failure is itself the diagnosis. **Fast failure means the packet reached the host. Slow failure means something on the path dropped it.**

> [!Question]
> You fix the bind: the app now listens on `0.0.0.0:8080`, and `ss -tlnp` confirms it. Someone then adds a firewall rule on the path that **silently drops** all traffic to port `8080`. What does `curl 10.0.1.5:8080` from the other machine show now?
> 
> ANS: It hangs, then fails with a timeout

That silent drop is exactly how AWS security groups behave, so this comes back shortly.

==🔴VPC:== A **VPC (Virtual Private Cloud)** is your own private, isolated network inside AWS. You choose its IP range (e.g. `10.0.0.0/16`), split it into subnets, and launch resources like EC2 instances into those subnets. Other AWS customers' traffic can't get in. Think of it as the office LAN you'd build yourself, except AWS runs the hardware and you set it up with route tables and firewalls instead of physical routers and cables.

You already know this: **a host sends each packet according to its destination IP, using a routing table.** If the destination is local, it delivers the packet directly. Otherwise it hands the packet to a gateway. A VPC changes nothing about that. It's a private network (for example `10.0.0.0/16`) split into **subnets**, and **every subnet is attached to a route table**.

Every route table starts with one route you can't remove:

|Destination|Target|
|---|---|
|`10.0.0.0/16`|`local`|

That route lets everything inside the VPC reach everything else inside it. Nothing more.

> [!Question]
> An EC2 instance sits in a subnet whose route table has **only** the `10.0.0.0/16 → local` route. The instance even has a public IP. It tries to reach `8.8.8.8`. What happens?
> 
> ANS: It fails: no route matches `8.8.8.8`, so the packet has nowhere to go

> [!NOTE]
> **EC2 (Elastic Compute Cloud)** is AWS's virtual machine service. An EC2 **instance** is a server you rent: you pick the CPU/RAM size and the OS image (often Linux), launch it into a subnet in your VPC, and then SSH in and run things like nginx, the same as on a physical box. It gets a private IP from the subnet and can also have a public IP.

The fix follows from how routing already works: add a route that matches _everything else_, and point it at something that connects to the internet.

|Destination|Target|
|---|---|
|`10.0.0.0/16`|`local`|
|`0.0.0.0/0`|`igw-…` (Internet Gateway)|

- **Most specific route wins.** A packet to `10.0.2.7` matches both routes. `/16` is more specific than `/0`, so it stays `local`. A packet to `8.8.8.8` matches only `0.0.0.0/0`, so it goes to the gateway. `0.0.0.0/0` is exactly the "default gateway" you already know.
- An **Internet Gateway (IGW)** is the VPC's door to the internet. You attach one per VPC. It translates between an instance's private IP and its public IP, one to one, in both directions. That's why the instance _also_ needs a public IP (or an Elastic IP, which is a fixed public IP) to use it.

> [!NOTE]
> **A subnet is public if and only if its route table has `0.0.0.0/0 → Internet Gateway`.** "Public" is purely a routing fact. It isn't a setting on the subnet, it isn't about the IP range, and it isn't about the security group.

> [!Question]
> You launch a web server that should be reachable from the internet. It has an Elastic IP, nginx listens on `0.0.0.0:443`, and the security group allows inbound `443` from `0.0.0.0/0`. Users' browsers **time out**. Its subnet's route table has only `10.0.0.0/16 → local`. What's the fix?
> 
> ANS: Add `0.0.0.0/0 → igw-…` to the subnet's route table


 ***The private subnet:***
Some machines should **never** accept connections from the internet: databases, internal app servers. You put them in a subnet with no `0.0.0.0/0 → IGW` route and no public IP, so nothing on the internet can reach them.

But they still need to reach _out_ sometimes, for example `apt update` or pulling a Docker image. You already know the tool for ==🔴"many private hosts sharing one public address, outbound only": **SNAT**.==

> [!important]
> It's about **who starts the connection**, seen from your instance:
> 
> - **Inbound**: someone else starts it and connects _to_ your instance. Example: a user's browser connecting to your web server on port `443`.
> - **Outbound**: your instance starts it and connects _out_ to something else. Example: your server running `apt update` and contacting a package mirror.
> 
> Packets travel both ways in either case, because replies go back to whoever started the connection. "Inbound" and "outbound" only name who sent the first SYN.

---


> [!Question]
> A database instance in a **private** subnet (no public IP) needs to run `apt update`, but must stay unreachable from the internet. What should its subnet's route table point `0.0.0.0/0` at?
> 
> ANS: A NAT Gateway that sits in a public subnet

You chose **route `0.0.0.0/0` straight to the Internet Gateway and block inbound traffic with the security group**. That fails here, and the reason is something we already covered.

**The IGW only translates one to one, private IP ↔ public IP.** The database has **no public IP**. When its packet reaches the IGW with source `10.0.2.9`, the IGW has no public address to swap in. A private address can't go out on the internet, because nobody could send a reply back to it. So nothing comes back, and `apt update` times out.

==🔴We need SNAT:== many private hosts going out through one public address, outbound only. In AWS that's a **NAT Gateway**:

1. The DB sends a packet `10.0.2.9 → mirror`. The private subnet's route table says `0.0.0.0/0 → nat-…`.
2. The NAT GW rewrites the source to **its own** address and remembers the mapping.
3. The NAT GW needs a way out of the VPC itself, so it must sit in a **public** subnet whose route table has `0.0.0.0/0 → igw-…`. It also has an Elastic IP, which the IGW can translate.
4. The reply comes back to the NAT GW, which looks up its mapping and forwards the reply to `10.0.2.9`.

A SYN that _starts_ on the internet has no mapping at the NAT GW to match. So nobody outside can open a connection to the database.


``` mermaid
graph LR
  DB["DB 10.0.2.9 (private subnet)"] -->|"0.0.0.0/0 → NAT GW"| NAT["NAT Gateway + Elastic IP (public subnet)"]
  NAT -->|"0.0.0.0/0 → IGW"| IGW["Internet Gateway"]
  IGW --> NET["Internet"]

```

> [!NOTE]
> **Public subnet:** `0.0.0.0/0 → IGW`, so traffic can start from either side.  
> **Private subnet:** `0.0.0.0/0 → NAT GW`, and that NAT GW lives in a public subnet. Traffic can only start from inside.  
> The two kinds of subnet differ only in their **route tables**.

> [!Question]
> An app server sits in a private subnet with `0.0.0.0/0 → nat-…`. The NAT Gateway was created **in that same private subnet**. `docker pull` on the app server times out. What's wrong?
> 
> ANS: The NAT GW has no path to the internet, because its own subnet has no `0.0.0.0/0 → IGW` route

> [!Question]
> nginx listens on `0.0.0.0:443` in a public subnet. The routes are correct. The security group has **no inbound rule for 443**. What does a user's browser see?
> 
> ANS: It hangs, then times out

### What `0.0.0.0` actually means

Binding to `0.0.0.0` answers one question: **which of this machine's own addresses will the socket accept a SYN on?** The answer is "any of them": `10.0.1.10`, `127.0.0.1`, and so on. It's a matching rule on the packet's **destination** address.

It is **not** a permission. It says nothing about who may send the packet, and it can't affect anything that happens _before_ the packet reaches the kernel.

### Where the security group sits

Look at the packet tables the helper gave you. The SG check happens at the instance's **network interface**, _before_ the packet is handed to the instance's kernel. It's enforced by AWS's network, outside your OS. Nothing you configure inside Linux, bind address included, can override it.

```mermaid
graph LR
  C["Browser SYN"] --> R["Route tables"] --> N["NACL (subnet)"] --> S["Security group (interface)"] --> K["Instance kernel"] --> L["Socket bound to 0.0.0.0:443?"]

```

The SG has no rule for 443, so it drops the SYN at the third box. The kernel never sees it, so neither a SYN-ACK nor an RST comes back. **Silence, so a timeout.**

> [!NOTE]
> **NACL** stands for **Network Access Control List**. It's a firewall attached to a **subnet**, so it filters every packet entering or leaving that subnet. A security group, by contrast, is attached to one instance's network interface.
> 

> [!important]
> A packet has to pass **every** gate in order: route → NACL → SG → kernel → listening socket. The **first** gate that fails decides what the client sees:
> 
> - Fails at a route, NACL or SG → **dropped → timeout**
> - Gets to the kernel but no socket matches → **RST → refused**
> - A socket matches → **SYN-ACK → connected**

So a correct bind is necessary but not sufficient. It only matters for packets that make it through all the earlier gates.


> [!Question]
> Same web server. You fix the security group so it allows inbound `443` from `0.0.0.0/0`, and the routes are correct. But nginx has **crashed**: nothing is listening on any port 443. What does a user's browser see?
> 
> ANS: An immediate _connection refused_

## Stateful vs stateless

Every TCP connection has two directions. The browser sends from some random high port on its side, say `203.0.113.5:51234`, to `10.0.1.10:443`. The server's replies go back the other way, from `:443` to `:51234`. That random client-side port is called an **ephemeral port**. It's chosen fresh for each connection, from a high range (roughly `1024–65535`).

A firewall can handle those replies in one of two ways:

- **Stateful (security group):** it remembers each connection it allowed. Replies on that connection are let through automatically, whatever the rules say.
- **Stateless (NACL):** it remembers nothing. Every packet, replies included, is checked against the rules on its own, as if it were the first packet ever seen.