"""HTTP notification endpoint for sending Discord messages from external scripts.

Listens on localhost:9800. Accepts POST /send with JSON body:

    {
        "channel_id": "123456789",
        "content": "optional text above embed, supports <@&role_id> mentions",
        "embed": {
            "title": "...",
            "description": "...",
            "color": 3003583
        }
    }

Only binds to 127.0.0.1 -- not accessible from outside the VPS.
"""

import logging

import discord
from aiohttp import web
from discord.ext import commands

logger = logging.getLogger(__name__)

LISTEN_HOST = "127.0.0.1"
LISTEN_PORT = 9800


class NotifyCog(commands.Cog):
    def __init__(self, bot: commands.Bot):
        self.bot = bot
        self.app = web.Application()
        self.app.router.add_post("/send", self.handle_send)
        self.runner = None

    async def cog_load(self):
        self.runner = web.AppRunner(self.app)
        await self.runner.setup()
        site = web.TCPSite(self.runner, LISTEN_HOST, LISTEN_PORT)
        await site.start()
        logger.info(f"Notify endpoint listening on {LISTEN_HOST}:{LISTEN_PORT}")

    async def cog_unload(self):
        if self.runner:
            await self.runner.cleanup()
            logger.info("Notify endpoint stopped")

    async def handle_send(self, request: web.Request) -> web.Response:
        try:
            data = await request.json()
        except Exception:
            return web.json_response({"error": "invalid json"}, status=400)

        channel_id = data.get("channel_id")
        if not channel_id:
            return web.json_response({"error": "channel_id required"}, status=400)

        try:
            channel = self.bot.get_channel(int(channel_id))
            if not channel:
                channel = await self.bot.fetch_channel(int(channel_id))
        except Exception:
            return web.json_response({"error": "channel not found"}, status=404)

        content = data.get("content")
        embed = None
        embed_data = data.get("embed")
        if embed_data:
            embed = discord.Embed.from_dict(embed_data)

        if not content and not embed:
            return web.json_response({"error": "content or embed required"}, status=400)

        try:
            msg = await channel.send(
                content=content,
                embed=embed,
                allowed_mentions=discord.AllowedMentions(
                    roles=True, users=True, everyone=False
                ),
            )
            logger.info(f"Sent message {msg.id} to #{channel.name}")
            return web.json_response({"message_id": str(msg.id)})
        except Exception as e:
            logger.error(f"Failed to send message: {e}")
            return web.json_response({"error": str(e)}, status=500)


async def setup(bot: commands.Bot):
    await bot.add_cog(NotifyCog(bot))
