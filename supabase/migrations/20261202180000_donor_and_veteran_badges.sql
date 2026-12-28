-- Add Donor ($ any), Supporter ($19.99), Insider ($100), and Longest Active Usage badges
-- ('Top Translator', 'Legend' >=200h, 'Veteran' >=50h, 'Dedicated' >=10h, 'Active Translator' >=1h).

create or replace function public.lt_community_board(p_board text, p_search text default '', p_offset integer default 0)
returns jsonb language plpgsql stable security definer set search_path = '' as $$
declare
    v_month_start timestamptz := date_trunc('month', statement_timestamp() at time zone 'UTC') at time zone 'UTC';
    v_month_end timestamptz := (date_trunc('month', statement_timestamp() at time zone 'UTC') + interval '1 month') at time zone 'UTC';
    v_entries jsonb;
begin
    if p_board is null or p_board not in ('all', 'month', 'supporters') or p_offset is null or p_offset < 0
        or char_length(coalesce(p_search, '')) > 24 then
        raise exception using errcode = '22023', message = 'Invalid ranking query.';
    end if;
    if not exists (select 1 from community_private.settings where rankings_open) then
        return jsonb_build_object('open', false, 'entries', '[]'::jsonb);
    end if;

    with merged_board as (
        select u.user_id, range_agg(case when p_board = 'month'
            then tstzrange(greatest(u.started_at, v_month_start), least(u.ended_at, v_month_end), '[)')
            else tstzrange(u.started_at, u.ended_at, '[)') end) as intervals
        from community_private.usage_segments u
        join community_private.profiles p on p.user_id = u.user_id and p.public_usage
        where p_board <> 'supporters' and (p_board <> 'month' or (u.started_at < v_month_end and u.ended_at > v_month_start))
        group by u.user_id
    ), all_time_merged as (
        select u.user_id, range_agg(tstzrange(u.started_at, u.ended_at, '[)')) as intervals
        from community_private.usage_segments u
        join community_private.profiles p on p.user_id = u.user_id and p.public_usage
        group by u.user_id
    ), all_time_totals as (
        select a.user_id,
            floor(sum(extract(epoch from upper(i.period) - lower(i.period))))::bigint as active_seconds
        from all_time_merged a
        cross join lateral unnest(a.intervals) i(period)
        group by a.user_id
    ), all_time_ranked as (
        select t.user_id,
            t.active_seconds,
            rank() over (order by t.active_seconds desc) as usage_rank
        from all_time_totals t
        where t.active_seconds > 0
    ), usage_badges as (
        select r.user_id,
            array_remove(array[
                case when r.usage_rank = 1 then 'Top Translator' end,
                case
                    when r.active_seconds >= 720000 then 'Legend'
                    when r.active_seconds >= 180000 then 'Veteran'
                    when r.active_seconds >= 36000 then 'Dedicated'
                    when r.active_seconds >= 3600 then 'Active Translator'
                end
            ], null) as medals
        from all_time_ranked r
    ), usage_scores as (
        select p.nickname, p.nickname_key,
            floor(sum(extract(epoch from upper(i.period) - lower(i.period))))::bigint as score,
            p.user_id,
            p.public_support,
            p.show_medals
        from merged_board m
        cross join lateral unnest(m.intervals) i(period)
        join community_private.profiles p on p.user_id = m.user_id
        group by p.user_id, p.nickname, p.nickname_key, p.public_support, p.show_medals
    ), registered_support as (
        select p.nickname, p.nickname_key,
            sum(s.cents)::bigint as score,
            p.user_id,
            p.public_support,
            p.show_medals
        from community_private.net_support s
        join community_private.profiles p on p.user_id = s.user_id and p.public_support
        where p_board = 'supporters' and s.user_id is not null
        group by p.user_id, p.nickname, p.nickname_key, p.public_support, p.show_medals
    ), guest_support as (
        select v.guest_tag as nickname,
            lower(v.guest_tag) as nickname_key,
            sum(greatest(v.cents - coalesce(rev.rev_cents, 0), 0))::bigint as score,
            null::uuid as user_id,
            true as public_support,
            true as show_medals
        from community_private.verified_support v
        left join (
            select receipt_id, sum(cents)::bigint as rev_cents
            from community_private.support_reversals
            group by receipt_id
        ) rev on rev.receipt_id = v.receipt_id
        where p_board = 'supporters' and v.user_id is null and v.guest_tag is not null
        group by v.guest_tag
    ), paid_medals as (
        select s.user_id,
            array_agg(distinct case s.offer
                when 'insider' then 'Insider'
                when 'supporter' then 'Supporter'
                when 'donation' then 'Donor'
            end order by case s.offer
                when 'insider' then 'Insider'
                when 'supporter' then 'Supporter'
                when 'donation' then 'Donor'
            end) filter (where s.offer in ('insider', 'supporter', 'donation')) as medals
        from community_private.net_support s
        where s.cents > 0 and s.user_id is not null
        group by s.user_id
    ), combined as (
        select * from usage_scores
        union all
        select * from registered_support
        union all
        select * from guest_support
    ), ranked as (
        select rank() over (order by c.score desc) as rank,
            c.nickname, c.nickname_key, c.score, c.user_id, c.public_support,
            case
                when c.user_id is null then array['Donor']::text[]
                when c.show_medals then coalesce(pm.medals, array[]::text[]) || coalesce(ub.medals, array[]::text[])
                else array[]::text[]
            end as medals
        from combined c
        left join paid_medals pm on pm.user_id = c.user_id
        left join usage_badges ub on ub.user_id = c.user_id
        where c.score > 0
    ), page as (
        select * from ranked r
        where strpos(r.nickname_key, lower(trim(normalize(coalesce(p_search, ''), NFKC)))) > 0
        order by r.rank, r.nickname_key limit 50 offset p_offset
    )
    select coalesce(jsonb_agg(jsonb_build_object(
        'rank', r.rank,
        'nickname', r.nickname,
        'score', r.score,
        'medals', r.medals,
        'supportCents', case when r.user_id is null then r.score when r.public_support then coalesce(t.cents, 0) end
    ) order by r.rank, r.nickname_key), '[]'::jsonb)
    into v_entries
    from page r
    left join lateral (
        select sum(s.cents)::bigint as cents
        from community_private.net_support s
        where r.user_id is not null and r.public_support and s.user_id = r.user_id
    ) t on true;

    return jsonb_build_object('open', true, 'entries', v_entries);
end;
$$;

revoke all on function public.lt_community_board(text, text, integer) from public, anon, authenticated;
grant execute on function public.lt_community_board(text, text, integer) to anon, authenticated;
