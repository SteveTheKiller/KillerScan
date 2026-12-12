#!/bin/bash
# Runs a command on a throwaway Linux LAN made of network namespaces, as a normal user.
# Usage, as root: linux-lan.sh <user> <command...>
# PING_SOCKETS=off takes away unprivileged ping, as some distributions do.
#
#   scanner  ks0 10.77.0.1/24 ---- switch A ---- 10.77.0.10   02:00:5E:10:00:10  answers everything
#                                          +---- 10.77.0.20   02:00:5E:10:00:20  answers only ARP
#                                          +---- 10.77.0.254  02:00:5E:10:00:FE  the default gateway
#   scanner  ks1 10.77.0.2/24 ---- switch B ---- 10.77.0.30   02:00:5E:10:00:30  same subnet, other wire
#   198.51.100.0/24 is routed by a policy rule through ks1, the way wg-quick and OpenVPN set up routes.
set -e
user=$1; shift
spaces="ks-scan ks-swa ks-swb ks-host10 ks-host20 ks-gw ks-host30"
clean() { for n in $spaces; do ip netns del $n 2>/dev/null || true; done; }
trap clean EXIT
clean
for n in $spaces; do ip netns add $n; ip -n $n link set lo up; done
for s in ks-swa ks-swb; do ip -n $s link add br0 type bridge; ip -n $s link set br0 up; done

# join <namespace> <interface> <mac> <address> <switch> <port>
join() {
    ip -n $5 link add $6 type veth peer name $2 netns $1
    ip -n $5 link set $6 master br0 up
    ip -n $1 link set $2 address $3 up
    ip -n $1 addr add $4 dev $2
}
join ks-scan   ks0  02:00:5e:10:00:01 10.77.0.1/24   ks-swa p1
join ks-host10 eth0 02:00:5e:10:00:10 10.77.0.10/24  ks-swa p2
join ks-host20 eth0 02:00:5e:10:00:20 10.77.0.20/32  ks-swa p3
join ks-gw     eth0 02:00:5e:10:00:fe 10.77.0.254/24 ks-swa p4
join ks-scan   ks1  02:00:5e:10:00:02 10.77.0.2/24   ks-swb p1
join ks-host30 eth0 02:00:5e:10:00:30 10.77.0.30/24  ks-swb p2

# Host 20 has no route back, so it can answer ARP and nothing else.
ip netns exec ks-host20 sysctl -qw net.ipv4.conf.all.rp_filter=0 net.ipv4.conf.eth0.rp_filter=0
# Two adapters on one subnet: each answers ARP only for its own address, and replies are kept.
ip netns exec ks-scan sysctl -qw net.ipv4.conf.all.rp_filter=0 net.ipv4.conf.ks0.rp_filter=0 net.ipv4.conf.ks1.rp_filter=0 \
    net.ipv4.conf.all.arp_ignore=1 net.ipv4.conf.all.arp_announce=2 net.ipv4.ip_unprivileged_port_start=0
[ "$PING_SOCKETS" = off ] && range="1 0" || range="0 2147483647"
ip netns exec ks-scan sysctl -qw net.ipv4.ping_group_range="$range"
ip -n ks-scan route add default via 10.77.0.254 dev ks0
ip -n ks-scan route add 198.51.100.0/24 via 10.77.0.30 dev ks1 table 99
ip -n ks-scan rule add to 198.51.100.0/24 lookup 99
ip -n ks-scan route add 192.0.2.0/24 via inet6 fe80::1 dev ks0
# A dummy link has no ARP, the same as a WireGuard one.
ip -n ks-scan link add ks2 type dummy
ip -n ks-scan link set ks2 up
ip -n ks-scan addr add 10.78.0.1/24 dev ks2

home=$(getent passwd "$user" | cut -d: -f6)
ip netns exec ks-scan setpriv --reuid="$user" --regid="$(id -g "$user")" --init-groups --inh-caps=-all \
    env HOME="$home" PATH="$home/.dotnet:$PATH" PING_SOCKETS="$PING_SOCKETS" "$@"
