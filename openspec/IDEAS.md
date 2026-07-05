- we will need to dynamically adjust telegram polling frequency based on the frequency of messages in the group, to keep up with the conversation. That said, agent latency will probably limit us here: there's no need to poll faster that the agent can process messages. 

- perform continuous analysis on chat members to identify their character, traits, interests, etc, probably as a post step after a reply was created by the bot. Use the profiles to inform replies.

- track conversation threads, store them in vector db if possible for semantic search. 

- save messages for full text search, probably in Elastic.