using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Bastion.Net
{
    /// <summary>A network address of the host, on the home network.</summary>
    public sealed class HostAddress
    {
        public string Address { get; set; } = "";
    }

    /// <summary>
    /// One of this machine's IPv4 networks: its interface, its address and mask. `Tunnel`: a VPN's or Tailscale's, which
    /// no partner at home is on.
    /// </summary>
    public sealed class LocalNetwork
    {
        public string Interface { get; set; } = "";
        public IPAddress Address { get; set; } = IPAddress.None;
        public IPAddress Mask { get; set; } = IPAddress.Broadcast;
        public bool Tunnel { get; set; }

        /// <summary>A home network's (HostAddresses.IsHome), not a tunnel's.</summary>
        public bool Home => !Tunnel && HostAddresses.IsHome(Address) && !IPAddress.IsLoopback(Address);

        /// <summary>Whether `address` is on this network (its mask).</summary>
        public bool Holds(IPAddress address)
        {
            var a = Address.GetAddressBytes();
            var m = Mask.GetAddressBytes();
            var b = address.GetAddressBytes();
            if (a.Length != 4 || m.Length != 4 || b.Length != 4) return false;
            for (int i = 0; i < 4; i++)
                if ((a[i] & m[i]) != (b[i] & m[i])) return false;
            return true;
        }

        /// <summary>«en0 192.168.1.30/24», «utun4 100.101.1.2/32 (túnel)»: for red.log.</summary>
        public override string ToString()
        {
            int bits = Mask.GetAddressBytes().Sum((b) => Convert.ToString(b, 2).Count((c) => c == '1'));
            return $"{Interface} {Address}/{bits}{(Tunnel ? " (túnel)" : "")}";
        }
    }

    /// <summary>
    /// This machine's addresses and networks (server index.ts hostAddresses), and the home network the game is played on
    /// since the 0.14.17 (Arturo, 28/11: «Todo en local»): the room takes no one from anywhere else (FromHome), and the
    /// start screen asks each address around it whether there is a game (SweepTargets).
    /// </summary>
    public static class HostAddresses
    {
        /// <summary>
        /// Virtual adapters (virtual machines, containers, WSL): no partner is on the other side. Windows names them in
        /// words; macOS and Linux by prefix. On macOS, bridge100 and up are made for virtual machines and containers
        /// (OrbStack, Docker); bridge0 is the Thunderbolt bridge, a real cable, and stays.
        /// </summary>
        private static readonly Regex Virtual = new Regex(@"vEthernet|Hyper-V|WSL|VirtualBox|VMware|^bridge1\d\d|^vmnet|^vboxnet|^docker|^veth|^br-|^virbr", RegexOptions.IgnoreCase);

        /// <summary>
        /// A VPN's or Tailscale's interface, by name (macOS utun, ipsec, ppp; WireGuard's wg) or by what Windows calls it.
        /// macOS has utun interfaces of its own too, but with no IPv4 address: Networks only lists IPv4.
        /// </summary>
        private static readonly Regex TunnelName = new Regex(@"^(utun|tun|tap|ppp|ipsec|gpd|wg)\d*$|tailscale|wireguard|wintun|\bvpn\b|anyconnect|fortinet|forticlient|globalprotect|pangp|openvpn|nordlynx|zscaler|tap-windows|proton|mullvad", RegexOptions.IgnoreCase);

        /// <summary>The home network's IPv4 addresses a partner can reach, the default route's first: for red.log and the welcome.</summary>
        public static List<HostAddress> List()
        {
            string? main = Outbound();
            var found = new List<HostAddress>();
            foreach (var n in Networks().Where((n) => n.Home))
            {
                string address = n.Address.ToString();
                if (found.Any((h) => h.Address == address)) continue;
                found.Add(new HostAddress { Address = address });
            }
            return found.OrderByDescending((h) => h.Address == main).ToList();
        }

        /// <summary>The network interfaces that are up and not virtual (by name or description).</summary>
        internal static IEnumerable<NetworkInterface> Interfaces()
        {
            NetworkInterface[] all;
            try
            {
                all = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch (Exception)
            {
                // A system that can't list them (NetworkInformationException, or one not done on it): none, then.
                return Array.Empty<NetworkInterface>();
            }
            return all.Where((n) => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && !Virtual.IsMatch(n.Name) && !Virtual.IsMatch(n.Description));
        }

        /// <summary>A house's network when its mask isn't known: a /24, as nearly every router gives.</summary>
        private static readonly IPAddress HouseMask = IPAddress.Parse("255.255.255.0");

        /// <summary>
        /// This machine's IPv4 networks (up, not virtual, not loopback), each with its mask and whether it is a tunnel. A
        /// house's address without a mask (or 0.0.0.0) is taken for a /24; and if no house's network is listed at all but
        /// the default route leaves from a house's address (a system that lists its interfaces badly: iOS is untried), that
        /// one, as a /24.
        /// </summary>
        public static List<LocalNetwork> Networks()
        {
            var found = new List<LocalNetwork>();
            foreach (var nic in Interfaces())
            {
                IPInterfaceProperties properties;
                try
                {
                    properties = nic.GetIPProperties();
                }
                catch (Exception)
                {
                    continue;
                }
                bool tunnel = nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel || nic.NetworkInterfaceType == NetworkInterfaceType.Ppp
                    || TunnelName.IsMatch(nic.Name) || TunnelName.IsMatch(nic.Description);
                foreach (var a in properties.UnicastAddresses)
                {
                    if (a.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a.Address)) continue;
                    IPAddress? mask = null;
                    try
                    {
                        mask = a.IPv4Mask;
                    }
                    catch (Exception)
                    {
                        /* not known: below */
                    }
                    if (mask == null || mask.Equals(IPAddress.Any)) mask = IsHome(a.Address) ? HouseMask : IPAddress.Broadcast;
                    // Tailscale's range (and the carriers' CG-NAT): never the house, whatever the interface is called.
                    found.Add(new LocalNetwork { Interface = nic.Name, Address = a.Address, Mask = mask, Tunnel = tunnel || IsShared(a.Address) });
                }
            }
            if (!found.Any((n) => n.Home) && RouteFrom(IPAddress.Parse("192.0.2.1")) is IPAddress outbound && IsHome(outbound) && !IPAddress.IsLoopback(outbound) && !found.Any((n) => n.Address.Equals(outbound)))
                found.Add(new LocalNetwork { Interface = "?", Address = outbound, Mask = HouseMask });
            return found;
        }

        /// <summary>100.64.0.0/10: Tailscale's addresses, and the ones carriers share among their clients (CG-NAT).</summary>
        public static bool IsShared(IPAddress address)
        {
            var b = address.GetAddressBytes();
            return b.Length == 4 && b[0] == 100 && b[1] >= 64 && b[1] < 128;
        }

        /// <summary>
        /// An address of the house: this machine, a private network's (10/8, 172.16/12, 192.168/16) or a self-assigned one
        /// (169.254/16: two computers on one cable). IPv6: this machine and a link's (fe80::/10). Neither Tailscale's nor
        /// the internet's.
        /// </summary>
        public static bool IsHome(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            if (IPAddress.IsLoopback(address)) return true;
            if (address.AddressFamily == AddressFamily.InterNetworkV6) return address.IsIPv6LinkLocal;
            var b = address.GetAddressBytes();
            if (b.Length != 4) return false;
            return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
        }

        /// <summary>Whether a connection's peer (address:port, as IConnection.Peer says it) is in the house (IsHome): the room takes no one else.</summary>
        public static bool FromHome(string peer)
        {
            return TryPeer(peer, out var address) && IsHome(address);
        }

        /// <summary>Whether a connection's peer is this machine (127.0.0.0/8, ::1): the host's own app, or a second copy beside it.</summary>
        public static bool FromThisMachine(string peer)
        {
            if (!TryPeer(peer, out var address)) return false;
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            return IPAddress.IsLoopback(address);
        }

        private static bool TryPeer(string peer, out IPAddress address)
        {
            var at = peer.LastIndexOf(':');
            var host = (at > 0 ? peer.Substring(0, at) : peer).Trim('[', ']');
            return IPAddress.TryParse(host, out address!);
        }

        /// <summary>
        /// The address this machine goes out from (its default route), or null without one. A UDP socket that only
        /// connects sends nothing: the system just picks the route. TEST-NET-1 (RFC 5737): nobody there, but routed like
        /// any outside address.
        /// </summary>
        public static string? Outbound()
        {
            return RouteFrom(IPAddress.Parse("192.0.2.1"))?.ToString();
        }

        /// <summary>The address this machine would send to `target` from (the system's route, nothing sent), or null without a way.</summary>
        public static IPAddress? RouteFrom(IPAddress target)
        {
            try
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Connect(new IPEndPoint(target, 9));
                return (socket.LocalEndPoint as IPEndPoint)?.Address;
            }
            catch (SocketException)
            {
                return null;
            }
        }

        /// <summary>
        /// Whether the way to `target`, in the house, goes through a VPN or Tailscale (contract 0.14.17 §3, cause 1): it
        /// leaves from a tunnel's address, or this machine is on `target`'s network but the system sends to it from
        /// elsewhere. `from`: RouteFrom(target).
        /// </summary>
        public static bool TunnelOnTheWay(IPAddress target, IPAddress? from, IReadOnlyList<LocalNetwork> networks)
        {
            if (from == null) return false;
            if (networks.Any((n) => n.Tunnel && n.Address.Equals(from))) return true;
            var holding = networks.Where((n) => n.Home && n.Holds(target)).ToList();
            return holding.Count > 0 && !holding.Any((n) => n.Address.Equals(from));
        }

        /// <summary>
        /// Whether the way to this machine's own home networks goes through a tunnel (TunnelOnTheWay to another address of
        /// each): a host's VPN would take the partner's answers away. `routeFrom`: RouteFrom, or the tests' own.
        /// </summary>
        public static bool TunnelOverHome(IReadOnlyList<LocalNetwork> networks, Func<IPAddress, IPAddress?> routeFrom)
        {
            foreach (var n in networks.Where((n) => n.Home))
            {
                var other = Neighbour(n);
                if (other != null && TunnelOnTheWay(other, routeFrom(other), networks)) return true;
            }
            return false;
        }

        /// <summary>Another address of `n`'s network than its own (the first host one), or null on a network of one.</summary>
        private static IPAddress? Neighbour(LocalNetwork n)
        {
            return Hosts(n, 32).FirstOrDefault((a) => !a.Equals(n.Address));
        }

        /// <summary>A VPN's or Tailscale's network with an address: one of them is on, whatever the routes say.</summary>
        public static bool TunnelUp(IReadOnlyList<LocalNetwork> networks)
        {
            return networks.Any((n) => n.Tunnel);
        }

        /// <summary>No home network at all (NoNetwork): the machine isn't on any network a partner could be on.</summary>
        public static bool NoHome(IReadOnlyList<LocalNetwork> networks)
        {
            return !networks.Any((n) => n.Home);
        }

        /// <summary>
        /// The addresses LanSweep asks (cuadro 199): each home network's other addresses, at most the /24 around this
        /// machine's (a 169.254/16 or a 10/8 would be thousands); never this machine's own, the network's or its broadcast.
        /// </summary>
        public static List<IPAddress> SweepTargets(IReadOnlyList<LocalNetwork> networks)
        {
            var own = new HashSet<IPAddress>(networks.Select((n) => n.Address));
            var found = new List<IPAddress>();
            var seen = new HashSet<IPAddress>();
            foreach (var n in networks.Where((n) => n.Home))
                foreach (var a in Hosts(n, 256))
                    if (!own.Contains(a) && seen.Add(a)) found.Add(a);
            return found;
        }

        /// <summary>The host addresses of `n`'s network, cut to the /24 around its address, at most `most` of them.</summary>
        private static IEnumerable<IPAddress> Hosts(LocalNetwork n, int most)
        {
            var a = n.Address.GetAddressBytes();
            var m = n.Mask.GetAddressBytes();
            if (a.Length != 4 || m.Length != 4) yield break;
            uint address = (uint)(a[0] << 24 | a[1] << 16 | a[2] << 8 | a[3]);
            uint mask = (uint)(m[0] << 24 | m[1] << 16 | m[2] << 8 | m[3]);
            // Never wider than a /24: a big network is asked only around this machine.
            mask |= 0xFFFFFF00u;
            uint first = address & mask;
            uint last = first | ~mask;
            // A /31 or a /32: no one else (a /31's other end is a point-to-point link, not a house).
            if (last - first < 2) yield break;
            int given = 0;
            for (uint h = first + 1; h < last && given < most; h++, given++)
                yield return new IPAddress(new[] { (byte)(h >> 24), (byte)(h >> 16), (byte)(h >> 8), (byte)h });
        }
    }
}
