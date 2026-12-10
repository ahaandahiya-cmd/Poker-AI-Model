\set ON_ERROR_STOP on
begin;
create role anon;
create role authenticated;
commit;
\i ops/community.sql
\i ops/coach.sql
begin;
set role anon;
select public.tellbook_submit('00000000-0000-4000-8000-000000000001',array_fill(3,array[24]));
select public.tellbook_submit('00000000-0000-4000-8000-000000000001',array_fill(3,array[24]));
do $$begin
    if (public.tellbook_snapshot()->>'ready')::boolean then raise exception 'insufficient cohort leaked'; end if;
    begin
        perform public.tellbook_submit(gen_random_uuid(),array_fill(99,array[24]));
        raise exception 'invalid submission accepted';
    exception when raise_exception then
        if sqlerrm <> 'invalid aggregate' then raise; end if;
    end;
    if has_table_privilege(current_user,'tellbook_private.receipt','select')
       or has_table_privilege(current_user,'tellbook_private.bucket','select')
       or has_function_privilege(current_user,'tellbook_private.issue_coach_pass()','execute') then
        raise exception 'private administration privilege exposed';
    end if;
end$$;
reset role;
do $$declare code text; id uuid:=gen_random_uuid();
begin
    if (select sum(batches) from tellbook_private.bucket)<>1 then raise exception 'duplicate accepted'; end if;
    insert into tellbook_private.bucket values(current_date-10,false,32,array_fill(96::bigint,array[24])),
        (current_date-10,true,12,array_fill(36::bigint,array[24]));
    if not (public.tellbook_snapshot()->>'ready')::boolean
       or (public.tellbook_snapshot()->'holdout'->>2)::integer<>36 then raise exception 'pool export failed'; end if;
    code:=tellbook_private.issue_coach_pass();
    if not public.tellbook_redeem(code,id) or not public.tellbook_redeem(code,id)
       or public.tellbook_redeem(code,gen_random_uuid()) then raise exception 'redemption failed';end if;
end$$;
rollback;
